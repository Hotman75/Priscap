using System.Collections.Immutable;
using PrinterApp.App.Documents;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents.Reading;
using PrinterApp.Editing;
using PrinterApp.Editing.Pages;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Work;

/// <summary>The pages that the user works on: those of a scan, those of a photocopy, and those of a document corrected before it is printed.</summary>
public sealed class WorkService : IDisposable
{
    private readonly WorkStore _scans, _copies, _prints;
    private readonly Desk _scan, _copy, _print;
    private readonly DocumentShelf _shelf;
    private readonly PageSaver _saver;
    private readonly PageReader _reader;
    private readonly WordEditor _words;
    private readonly SaveFolderChoice _folder;
    private readonly SemaphoreSlim _drawing = new(2);
    private readonly Task _cleaning;
    private readonly Lock _gate = new(), _taking = new();
    private int _saving;
    private bool _isHeld;
    /// <summary>What each desk last handed over to be printed, and its pages at that time.</summary>
    private readonly Dictionary<PageDesk, (string Id, ImmutableArray<EditedPage> Pages)> _sent = [];
    /// <summary>The pages of each desk that were last printed to their end.</summary>
    private readonly Dictionary<PageDesk, ImmutableArray<EditedPage>> _printed = [];
    /// <summary>The open document whose pages are on the desk of the prints. It changes each time the corrected pages replace it.</summary>
    private string? _taken;

    /// <param name="root">For the copies of the pages. On this computer, whatever drive the app is on.</param>
    /// <param name="language">The one the user reads, for instance "fr".</param>
    internal WorkService(
        string root, DataFolder data, DocumentShelf shelf, ContentStore content, ISystemFolders system, ITextRecognizer recognizer, Func<string> language, Action<Exception> report)
    {
        _shelf = shelf;
        _scans = new(Path.Combine(root, "scans"), TimeProvider.System, report);
        _copies = new(Path.Combine(root, "copies"), TimeProvider.System, report);
        _prints = new(Path.Combine(root, "prints"), TimeProvider.System, report);
        _scan = new(PageDesk.Scan, _scans, new(content, _drawing));
        _copy = new(PageDesk.Copy, _copies, new(content, _drawing));
        _print = new(PageDesk.Print, _prints, new(content, _drawing));
        _shelf.Removed += Forget;
        _folder = new(data, system, report);
        var traces = new SaveTraces(Path.Combine(root, "saving"));
        _reader = new(recognizer, language);
        _words = new(_reader);
        _saver = new(_folder, system, traces, _reader);
        var left = FindLeft(traces, report);
        // Neither a photocopy nor a print is kept: what a forced stop left is of no use.
        _cleaning = Task.Run(() =>
        {
            Try(() =>
            {
                foreach (var copy in _copies.FindUnfinished()) _copies.Discard(copy.Id);
            }, report);
            // Looking is enough: without a list of their pages, they are erased on the way.
            Try(() => _prints.FindUnfinished(), report);
            Try(() => SaveTraces.Clean(left, report), report);
        });
    }

    internal event Action<DeskState>? Changed
    {
        add
        {
            _scan.Changed += value;
            _copy.Changed += value;
            _print.Changed += value;
        }
        remove
        {
            _scan.Changed -= value;
            _copy.Changed -= value;
            _print.Changed -= value;
        }
    }

    /// <summary>Tells whether pages are still arriving on a desk: it can then be neither emptied nor saved.</summary>
    internal Func<PageDesk, bool> IsReceiving { get; set; } = _ => false;

    internal SaveFolder Folder => new(_folder.Name);

    internal Desk Of(PageDesk desk) => desk switch
    {
        PageDesk.Scan => _scan,
        PageDesk.Copy => _copy,
        PageDesk.Print => _print,
        _ => throw new BridgeException(BridgeErrorCodes.InvalidRequest),
    };

    internal void Turn(PageTurn order) => Of(order.Desk).Edit(d => d.Turn(Set(order.Pages), order.QuarterTurns));

    internal void Crop(PageCrop order) => Of(order.Desk).Edit(d =>
        d.Crop(Set(order.Pages), order.Frame is { } frame ? new CropBox(frame.Left, frame.Top, frame.Width, frame.Height) : null));

    internal void Delete(PageSet order) => Of(order.Desk).Edit(d => d.Delete(Set(order.Pages)));

    internal void Move(PageMove order) => Of(order.Desk).Edit(d => d.Move(Set(order.Pages), order.Before));

    internal void Undo(PageDesk desk) => Of(desk).Edit(d => d.Undo());

    internal void Redo(PageDesk desk) => Of(desk).Edit(d => d.Redo());

    internal void Close(PageDesk desk) => Settled(desk).Clear();

    /// <summary>Puts the pages of an open document on the desk of the prints. Those already there stay, with their corrections, if they are its own.</summary>
    /// <exception cref="BridgeException">The document is no longer open, or cannot be worked on.</exception>
    internal DeskState Take(string documentId)
    {
        lock (_taking)
        {
            if (_taken != documentId || _print.Pages is null)
            {
                var loan = _shelf.Borrow(documentId);
                _print.Take(loan.Name, new JoinedDocument([loan]));
                _taken = documentId;
            }
            return _print.State;
        }
    }

    internal OpenedDocument ToPrint(PageDesk desk, CancellationToken cancellationToken)
    {
        var document = Settled(desk).Document;
        var content = document.Pages;
        var pages = WorkFailures.Translate(document.Open);
        var count = pages.PageCount;
        if (count == 0)
        {
            pages.Dispose();
            throw new BridgeException(BridgeErrorCodes.PagesGone);
        }
        var isIncomplete = desk == PageDesk.Print && Enumerable.Range(0, count).Any(pages.IsIncomplete);
        string? source = null;
        if (desk == PageDesk.Print) lock (_taking) source = _taken;
        var id = _shelf.Add(document.Name, pages, source);
        lock (_gate) _sent[desk] = (id, content);
        if (cancellationToken.IsCancellationRequested)
        {
            // Nobody waits for it any more, thus nobody would close it.
            _shelf.Remove(id);
            cancellationToken.ThrowIfCancellationRequested();
        }
        // Before the interface closes the document that this one replaces.
        if (desk == PageDesk.Print) lock (_taking) _taken = id;
        return new(id, document.Name, count, isIncomplete, IsSigned: false);
    }

    internal TextLanguages TextLanguages => _reader.Languages;

    internal PageWords ReadWords(PageReference page, CancellationToken cancellationToken) => _words.Read(Of(page.Desk), page.Page, cancellationToken);

    internal WordChanged Correct(WordChange change, CancellationToken cancellationToken) => _words.Correct(Of(change.Desk), change, cancellationToken);

    internal SaveMeasure Measure(SaveOrder order, CancellationToken cancellationToken) => _saver.Measure(Settled(order.Desk), order, cancellationToken);

    internal SavedDocument Save(SaveOrder order, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_isHeld) throw new BridgeException(BridgeErrorCodes.Canceled);
            _saving++;
        }
        try
        {
            return _saver.Save(Settled(order.Desk), order, cancellationToken);
        }
        finally
        {
            lock (_gate) _saving--;
        }
    }

    /// <summary>To tell the pages that are done from those that still wait.</summary>
    internal void NotePrinted(string documentId)
    {
        lock (_gate)
        {
            foreach (var (desk, sent) in _sent)
                if (sent.Id == documentId) _printed[desk] = sent.Pages;
        }
    }

    /// <summary>True while closing the app would lose something: a file being written, or a photocopy or corrections that were not printed yet.</summary>
    internal bool IsBusy
    {
        get
        {
            lock (_gate)
            {
                return _saving > 0
                    || (_copy.Pages is { IsEmpty: false } copy && !WasPrinted(PageDesk.Copy, copy))
                    || (_print.Pages is { } print && print.Any(p => !p.Patches.IsEmpty) && !WasPrinted(PageDesk.Print, print));
            }
        }
    }

    /// <summary>Nothing can be saved until the answer is disposed.</summary>
    /// <returns>Null while <see cref="IsBusy"/>.</returns>
    internal IDisposable? TryHold()
    {
        lock (_gate)
        {
            if (_isHeld || IsBusy) return null;
            _isHeld = true;
            return new Hold(this);
        }
    }

    internal void ShowSaved() => _saver.ShowLast();

    internal async Task<SaveFolder> ChooseFolderAsync(CancellationToken cancellationToken)
    {
        await _folder.ChooseAsync(cancellationToken);
        return Folder;
    }

    internal UnfinishedScans Unfinished() => WorkFailures.Translate(() =>
        new UnfinishedScans([.. _scans.FindUnfinished().OrderByDescending(d => d.Changed).Select(d => new UnfinishedScan(d.Id, d.Name, d.PageCount))]));

    internal void Resume(string id) => Settled(PageDesk.Scan).Resume(id);

    internal void Discard(string id) => WorkFailures.Translate(() => _scans.Discard(id));

    public void Dispose()
    {
        _scan.Close(keeps: true);
        _copy.Close(keeps: false);
        _shelf.Removed -= Forget;
        _print.Close(keeps: false);
        _cleaning.Wait(TimeSpan.FromSeconds(1));
        _reader.Dispose();
    }

    private bool WasPrinted(PageDesk desk, ImmutableArray<EditedPage> pages) => _printed.TryGetValue(desk, out var printed) && printed == pages;

    /// <summary>The document was closed: nobody will print its corrected pages any more.</summary>
    private void Forget(string documentId)
    {
        lock (_taking)
        {
            if (_taken != documentId) return;
            _taken = null;
            _print.Clear();
        }
    }

    private Desk Settled(PageDesk desk) => IsReceiving(desk) ? throw new BridgeException(BridgeErrorCodes.AlreadyScanning) : Of(desk);

    private static IReadOnlyList<string> FindLeft(SaveTraces traces, Action<Exception> report)
    {
        IReadOnlyList<string> left = [];
        Try(() => left = traces.FindLeft(), report);
        return left;
    }

    private static void Try(Action work, Action<Exception> report)
    {
        try
        {
            work();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            report(ex);
        }
    }

    private static HashSet<int> Set(IReadOnlyList<int> pages) => [.. pages];

    private sealed class Hold(WorkService work) : IDisposable
    {
        public void Dispose()
        {
            lock (work._gate) work._isHeld = false;
        }
    }
}
