using System.Collections.Immutable;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;
using PrinterApp.Editing;
using PrinterApp.Editing.Inspection;
using PrinterApp.Editing.Pages;
using PrinterApp.Export;

namespace PrinterApp.App.Work;

/// <summary>Saves pages in the folder of the user. Never writes over a file, and never leaves a part of one under its final name.</summary>
internal sealed class PageSaver(SaveFolderChoice folder, ISystemFolders system, SaveTraces traces, PageReader reader)
{
    private const int MostAttempts = 1000;

    private volatile string? _last;

    public SaveMeasure Measure(Desk desk, SaveOrder order, CancellationToken cancellationToken) => WorkFailures.Translate(() =>
    {
        var document = desk.Document;
        var kept = PagesOf(desk, order);
        var shown = ShownIn(order, document, kept, cancellationToken);
        using var pages = document.Open(shown);
        // Without a language, the weight of a PDF is still worth knowing: the text adds little to it.
        var isRead = PageWriter.IsMadeOfText(order.Format) || LanguagesFor(order)?.Used is not null;
        var writer = new PageWriter(pages, order, isRead ? ReadFor(order, document, shown, pages, cancellationToken) : null, DetailsOf(order.Name), reader.Recognizer);
        long bytes = 0;
        for (var file = 0; file < writer.Files; file++)
        {
            using var output = new MeasuringStream();
            writer.Write(file, output, cancellationToken);
            bytes += output.Length;
        }
        return new SaveMeasure(bytes, writer.Fits);
    });

    public SavedDocument Save(Desk desk, SaveOrder order, CancellationToken cancellationToken)
    {
        var document = desk.Document;
        var kept = PagesOf(desk, order);
        // Chosen once: the user may pick another one meanwhile.
        var (place, placeName) = (folder.Path, folder.Name);
        if (!Directory.Exists(place)) throw new BridgeException(BridgeErrorCodes.FolderUnavailable);

        var shown = WorkFailures.Translate(() => ShownIn(order, document, kept, cancellationToken));
        using var pages = WorkFailures.Translate(() => document.Open(shown));
        var words = WorkFailures.Translate(() => ReadFor(order, document, shown, pages, cancellationToken));
        if (PageWriter.IsMadeOfText(order.Format) && words?.Any(w => w.Count > 0) != true && !WorkFailures.Translate(() => HasPictures(order, pages, cancellationToken)))
            throw new BridgeException(BridgeErrorCodes.NoTextFound);
        var extension = PageWriter.ExtensionOf(order.Format);
        var name = FileNames.Clean(order.Name, extension) ?? FileNames.Clean(document.Name, extension) ?? "Scan";
        var writer = new PageWriter(pages, order, words, DetailsOf(name), reader.Recognizer);
        List<string> parts = [];
        try
        {
            var bytes = WorkFailures.Translate(() => WriteParts(writer, place, parts, cancellationToken));
            var files = InFolder(() => GiveNames(parts, place, name, extension));
            _last = files[0];
            desk.MarkSaved(document, kept);
            return new(Path.GetFileName(files[0]), placeName, files.Count, bytes, writer.Fits, writer.LosesPassword);
        }
        finally
        {
            foreach (var part in parts)
            {
                if (TryDelete(part)) traces.Forget(part);
            }
        }
    }

    public void ShowLast()
    {
        if (_last is not { } file || !File.Exists(file)) throw new BridgeException(BridgeErrorCodes.DocumentGone);
        system.Show(file);
    }

    private TextLanguages? LanguagesFor(SaveOrder order) => order.Format == SaveFormat.SearchablePdf || PageWriter.IsMadeOfText(order.Format) ? reader.Languages : null;

    /// <summary>"und" is the tag for a language that is not known.</summary>
    private TextDetails DetailsOf(string title) => new(title, reader.Languages.Used ?? "und");

    /// <summary>The pages as they go to the file: those of a web page have to be straight.</summary>
    private static IReadOnlyList<EditedPage> ShownIn(SaveOrder order, WorkingDocument document, ImmutableArray<EditedPage> kept, CancellationToken cancellationToken) =>
        PageWriter.IsRebuilt(order.Format) ? StraightPages.Of(document, kept, cancellationToken) : kept;

    private IReadOnlyList<IReadOnlyList<PageWord>>? ReadFor(
        SaveOrder order, WorkingDocument document, IReadOnlyList<EditedPage> shown, IOpenDocument pages, CancellationToken cancellationToken)
    {
        if (LanguagesFor(order) is not { } languages) return null;
        return reader.Read(document, shown, pages, languages.Used ?? throw new BridgeException(BridgeErrorCodes.TextNotRead), cancellationToken);
    }

    /// <summary>Whether pages without a word are still worth a file: a web page shows their pictures.</summary>
    private static bool HasPictures(SaveOrder order, IOpenDocument pages, CancellationToken cancellationToken) =>
        order.Format == SaveFormat.WebLayout
        && Enumerable.Range(0, pages.PageCount).Any(i => !PageInspector.Inspect(pages, i, mayBeStuck: false, cancellationToken).IsBlank);

    private static ImmutableArray<EditedPage> PagesOf(Desk desk, SaveOrder order)
    {
        if (order.MaximumBytes is <= 0 or > PdfExportSettings.HighestMaximum) throw new BridgeException(BridgeErrorCodes.InvalidRequest);
        var pages = desk.Document.Pages;
        return pages.IsEmpty ? throw new BridgeException(BridgeErrorCodes.PagesGone) : pages;
    }

    private long WriteParts(PageWriter writer, string place, List<string> parts, CancellationToken cancellationToken)
    {
        long bytes = 0;
        for (var file = 0; file < writer.Files; file++)
        {
            var part = Path.Combine(place, SaveTraces.NewPart());
            traces.Note(part);
            using var output = InFolder(() => new FileStream(part, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None));
            parts.Add(part);
            writer.Write(file, output, cancellationToken);
            output.Flush(flushToDisk: true);
            bytes += output.Length;
        }
        cancellationToken.ThrowIfCancellationRequested();
        return bytes;
    }

    /// <summary>All the files get the same number, the first that is free for each of them.</summary>
    private static List<string> GiveNames(List<string> parts, string place, string name, string extension)
    {
        for (var attempt = 1; ; attempt++)
        {
            List<string> wanted = [.. FileNames.Of(name, extension, parts.Count, attempt).Select(n => Path.Combine(place, n))];
            if (attempt < MostAttempts && wanted.Any(Path.Exists)) continue;
            var given = 0;
            try
            {
                for (; given < parts.Count; given++) File.Move(parts[given], wanted[given]);
                return wanted;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Those already moved are ours: they go back, so that nothing is saved by halves.
                var areBack = true;
                for (var i = 0; i < given; i++) areBack &= TryMoveBack(wanted[i], parts[i]);
                // Taken by another program in between.
                if (!areBack || attempt >= MostAttempts || !Path.Exists(wanted[given])) throw;
            }
        }
    }

    private static T InFolder<T>(Func<T> work)
    {
        try
        {
            return work();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new BridgeException(WorkFailures.IsDiskFull(ex) ? BridgeErrorCodes.DiskFull : BridgeErrorCodes.FolderUnavailable, inner: ex);
        }
    }

    private static bool TryMoveBack(string file, string part)
    {
        try
        {
            File.Move(file, part);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(file);
            return false;
        }
    }

    /// <returns>False when the file may still be there, for instance on a drive that is gone.</returns>
    private static bool TryDelete(string part)
    {
        try
        {
            File.Delete(part);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
