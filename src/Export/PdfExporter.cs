using PrinterApp.Documents;
using PrinterApp.Documents.Pdf.Writing;
using PrinterApp.Documents.Pdf.Writing.Archive;

namespace PrinterApp.Export;

/// <summary>Writes a document as a PDF, as light as it is asked to be.</summary>
public static class PdfExporter
{
    /// <param name="output">Left open. Nothing is written when the file cannot fit.</param>
    /// <exception cref="DocumentException">A page cannot be read.</exception>
    /// <exception cref="IOException">The output cannot be written.</exception>
    public static PdfExportResult Write(IOpenDocument document, PdfExportSettings settings, Stream output, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(output);
        if (settings.MaximumBytes is <= 0 or > PdfExportSettings.HighestMaximum)
            throw new ArgumentOutOfRangeException(nameof(settings), settings.MaximumBytes, "This size cannot be asked for.");
        if (settings.Words is { } words && words.Count != document.PageCount) throw new ArgumentException("Each page needs its words.", nameof(settings));
        if (settings is { IsArchive: true, Words: not null }) throw new ArgumentException("A file to be archived holds no words.", nameof(settings));
        var wanted = PictureQuality.Of(settings.Quality);
        var planner = new PagePlanner(document, settings.IsArchive, wanted, cancellation);
        var pages = wanted is { } quality ? planner.Reduce(quality)! : planner.Plan();
        var (written, result) = settings.MaximumBytes is { } maximum
            ? WriteWithin(maximum, pages, wanted, planner, settings, output, cancellation)
            : WriteAll(pages, settings, output, cancellation);
        var losesPassword = Enumerable.Range(0, document.PageCount).Any(document.IsProtected) && !PdfWriter.IsWholeFile(ToPages(written, settings.Words));
        return result with { LosesPassword = losesPassword };
    }

    private static (IReadOnlyList<PlannedPage> Pages, PdfExportResult Result) WriteAll(
        IReadOnlyList<PlannedPage> pages, PdfExportSettings settings, Stream output, CancellationToken cancellation)
    {
        var counter = new CountingOutput(output);
        WriteFile(pages, settings, counter, cancellation);
        return (pages, new(counter.Length, Fits: true, CountDrawn(pages), LosesPassword: false));
    }

    private static (IReadOnlyList<PlannedPage> Pages, PdfExportResult Result) WriteWithin(
        long maximum, IReadOnlyList<PlannedPage> first, PictureQuality? wanted, PagePlanner planner,
        PdfExportSettings settings, Stream output, CancellationToken cancellation)
    {
        var whole = TryWrite(first);
        if (whole.Result.Fits) return whole;
        // A page that takes no more than its share is not what makes the file too heavy.
        var share = maximum / first.Count;
        foreach (var step in PictureQuality.Steps.Where(s => wanted is not { } w || !s.IsBetterThan(w)))
            if (planner.Reduce(step, share, maximum) is { } pages && TryWrite(pages) is { Result.Fits: true } reduced) return reduced;
        var last = TryWrite(planner.Reduce(PictureQuality.Steps[^1], threshold: 0)!);
        // Light pages can weigh more once drawn. The other attempts depend on the maximum: they are not to be promised.
        return last.Result.Fits || last.Result.Bytes <= whole.Result.Bytes ? last : whole;

        (IReadOnlyList<PlannedPage> Pages, PdfExportResult Result) TryWrite(IReadOnlyList<PlannedPage> pages)
        {
            var file = new BoundedOutput(maximum);
            WriteFile(pages, settings, file, cancellation);
            if (file.Fits) file.CopyKeptTo(output);
            return (pages, new(file.Length, file.Fits, CountDrawn(pages), LosesPassword: false));
        }
    }

    private static void WriteFile(IReadOnlyList<PlannedPage> pages, PdfExportSettings settings, Stream output, CancellationToken cancellation)
    {
        if (settings.IsArchive) ArchiveWriter.Write([.. pages.Select(p => p.Page)], output, cancellation);
        else PdfWriter.Write(ToPages(pages, settings.Words), output, cancellation);
    }

    private static PdfPage[] ToPages(IReadOnlyList<PlannedPage> pages, IReadOnlyList<IReadOnlyList<PageWord>>? words) =>
        [.. pages.Select((p, i) => words is not null && !PdfWriter.HasOwnText(p.Page) ? p.Page with { Words = words[i] } : p.Page)];

    private static int CountDrawn(IReadOnlyList<PlannedPage> pages) => pages.Count(p => p.IsDrawn);
}
