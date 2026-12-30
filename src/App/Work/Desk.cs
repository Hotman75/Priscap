using System.Collections.Immutable;
using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;
using PrinterApp.Editing;
using PrinterApp.Editing.Inspection;
using PrinterApp.Editing.Pages;

namespace PrinterApp.App.Work;

/// <summary>Where the pages of one document wait, and what the interface is told of them. Safe to call from several threads.</summary>
internal sealed class Desk(PageDesk kind, WorkStore store, PagePictures pictures)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<int, PageNote> _notes = [];
    private WorkingDocument? _document;
    private string _id = "";
    private bool _isClosed;

    /// <summary>Raised in order, from any thread.</summary>
    public event Action<DeskState>? Changed;

    public DeskState State
    {
        get { lock (_gate) return Describe(); }
    }

    /// <summary>Null when the desk is empty.</summary>
    public ImmutableArray<EditedPage>? Pages
    {
        get { lock (_gate) return _document?.Pages; }
    }

    /// <exception cref="BridgeException">The desk is empty.</exception>
    public WorkingDocument Document
    {
        get { lock (_gate) return _document ?? throw new BridgeException(BridgeErrorCodes.PagesGone); }
    }

    /// <summary>Adds the pages of a file at the end, in a new document when the desk is empty.</summary>
    /// <param name="mustBeWhole">Refuses a picture whose end is missing.</param>
    /// <returns>The identifiers of the new pages.</returns>
    public IReadOnlyList<int> Add(string name, Stream file, bool mustBeWhole, CancellationToken cancellationToken)
    {
        WorkingDocument document;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            if (_document is null) Put(store.Create(name));
            document = _document!;
        }
        try
        {
            return [.. document.Add(file, mustBeWhole: mustBeWhole, cancellation: cancellationToken).Select(p => p.Id)];
        }
        finally
        {
            Announce();
        }
    }

    /// <summary>Replaces what is on the desk with the pages of an open document.</summary>
    /// <param name="lent">Belongs to the desk from now on, even when it is refused.</param>
    /// <exception cref="BridgeException">The pages cannot be worked on. The desk is as it was.</exception>
    public void Take(string name, IOpenDocument lent)
    {
        lock (_gate)
        {
            WorkingDocument document;
            try
            {
                if (_isClosed) throw new BridgeException(BridgeErrorCodes.Canceled);
                document = WorkFailures.Translate(() => store.Create(name, lent));
            }
            catch
            {
                lent.Dispose();
                throw;
            }
            Empty();
            Put(document);
            Tell();
        }
    }

    /// <summary>Straightens the pages, and cuts the photos out, as found. Those that the user changed meanwhile stay as they are.</summary>
    public void Tidy(IReadOnlyDictionary<int, PageFindings> findings)
    {
        lock (_gate)
        {
            if (_document is null || findings.Count == 0) return;
            foreach (var (page, found) in findings) _notes[page] = new(found.Slant, found.Content, found.IsBlank, found.IsStuck);
            try
            {
                _document.Tidy(findings);
            }
            finally
            {
                Tell();
            }
        }
    }

    /// <exception cref="BridgeException">The desk is empty, or the change could not be made. The pages are as they were.</exception>
    public void Edit(Action<WorkingDocument> change)
    {
        lock (_gate)
        {
            var document = Document;
            WorkFailures.Translate(() => change(document));
            Tell();
        }
    }

    /// <summary>Puts back a document that was not saved.</summary>
    /// <exception cref="BridgeException">It is gone, or the desk holds pages that would be lost.</exception>
    public void Resume(string id)
    {
        lock (_gate)
        {
            if (_isClosed) throw new BridgeException(BridgeErrorCodes.Canceled);
            if (_document is { IsSaved: false }) throw new BridgeException(BridgeErrorCodes.InvalidRequest);
            var document = WorkFailures.Translate(() => store.Resume(id)) ?? throw new BridgeException(BridgeErrorCodes.PagesGone);
            Empty();
            Put(document);
            Tell();
        }
    }

    public void MarkSaved(WorkingDocument document, ImmutableArray<EditedPage> pages)
    {
        lock (_gate)
        {
            document.MarkSaved(pages);
            Tell();
        }
    }

    /// <summary>Empties the desk, and erases its files.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            if (_document is null) return;
            Empty();
            Tell();
        }
    }

    /// <summary>The app stops.</summary>
    /// <param name="keeps">Whether pages that were not saved are to be offered at the next start.</param>
    public void Close(bool keeps)
    {
        lock (_gate)
        {
            _isClosed = true;
            if (keeps) _document?.Leave();
            Empty();
        }
    }

    private void Announce()
    {
        lock (_gate)
        {
            // The first page could not be used: there is nothing to work on.
            if (_document is { Pages.IsEmpty: true, NextUndo: null }) Empty();
            Tell();
        }
    }

    private void Put(WorkingDocument document) => (_document, _id) = (document, Guid.NewGuid().ToString("N"));

    private void Empty()
    {
        pictures.Clear();
        _notes.Clear();
        _document?.Dispose();
        _document = null;
    }

    /// <summary>Raised under the lock, so that nobody hears of an old state after a new one.</summary>
    private void Tell()
    {
        if (!_isClosed) Changed?.Invoke(Describe());
    }

    private DeskState Describe() => new(kind, _document is not { } document ? null : new(
        _id, document.Name, pictures.Publish(document, _notes), Same(document.NextUndo), Same(document.NextRedo), document.IsSaved));

    private static PageEdit? Same(EditKind? kind) => kind is { } known ? HealthReport.Same<PageEdit>(known) : null;
}
