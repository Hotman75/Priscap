using PrinterApp.Documents;
using PrinterApp.Documents.Pdf.Writing;
using PrinterApp.Documents.Pdf.Writing.Archive;

namespace PrinterApp.Export;

/// <summary>Chooses, for each page, between leaving it as it is and drawing it.</summary>
/// <param name="isArchive">The file is for <see cref="ArchiveWriter"/>.</param>
/// <param name="wanted">What is asked for, if anything.</param>
internal sealed class PagePlanner(IOpenDocument document, bool isArchive, PictureQuality? wanted, CancellationToken cancellation)
{
    /// <summary>Under this, drawing a page would lose its text for little.</summary>
    private const long LightPage = 200 * 1024;

    /// <summary>
    /// How the pages that cannot be kept are first drawn. In a file to be archived these are all those of a PDF:
    /// drawing them better than asked would take twice the time and the memory.
    /// </summary>
    private readonly PictureQuality _first = isArchive ? wanted ?? PictureQuality.Finest : PictureQuality.Finest;

    private readonly Dictionary<int, bool> _staysTheSame = [];
    private PlannedPage[]? _originals;
    private bool _isWeighed;

    /// <summary>The pages as good as they can be.</summary>
    public IReadOnlyList<PlannedPage> Plan() => Settle([.. Originals], PictureQuality.Finest);

    private PlannedPage[] Originals => _originals ??= PlanOriginals();

    /// <param name="threshold">Lighter pages are left as they are. Null for the usual one.</param>
    /// <param name="maximum">Gives up as soon as the drawn pages pass it.</param>
    /// <returns>Null when it gave up.</returns>
    public IReadOnlyList<PlannedPage>? Reduce(PictureQuality quality, long? threshold = null, long maximum = long.MaxValue)
    {
        Weigh();
        var limit = threshold ?? LightPage;
        var pages = new PlannedPage[Originals.Length];
        long drawn = 0;
        for (var i = 0; i < pages.Length; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            var isDone = Originals[i].IsDrawn && quality == _first;
            pages[i] = Originals[i].Bytes > limit && !isDone ? Lighter(Originals[i], Draw(i, quality)) : Originals[i];
            if (pages[i].Page is PicturePage && (drawn += pages[i].Bytes) > maximum) return null;
        }
        return Settle(pages, quality);
    }

    /// <summary>Out of its file, a page may change: it is then drawn. See <see cref="PdfWriter.StaysTheSame"/>.</summary>
    private PlannedPage[] Settle(PlannedPage[] pages, PictureQuality quality)
    {
        if (PdfWriter.IsWholeFile([.. pages.Select(p => p.Page)])) return pages;
        for (var i = 0; i < pages.Length; i++)
            if (pages[i].Page is KeptPage { Origin: var origin } && !StaysTheSame(i, origin)) pages[i] = Draw(i, quality);
        return pages;
    }

    private bool StaysTheSame(int page, PageOrigin origin)
    {
        cancellation.ThrowIfCancellationRequested();
        if (_staysTheSame.TryGetValue(page, out var known)) return known;
        return _staysTheSame[page] = On(page, () => PdfWriter.StaysTheSame(origin, cancellation));
    }

    private static PlannedPage Lighter(PlannedPage original, PlannedPage drawn) => drawn.Bytes < original.Bytes ? drawn : original;

    private PlannedPage Draw(int page, PictureQuality quality)
    {
        var jpeg = On(page, () => PageDrawing.ToJpeg(document, page, quality, cancellation));
        return new(new PicturePage(document.GetPageSize(page), jpeg), jpeg.Length) { IsDrawn = true };
    }

    private PlannedPage[] PlanOriginals()
    {
        var pages = new PlannedPage[document.PageCount];
        for (var i = 0; i < pages.Length; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            pages[i] = document.GetOrigin(i) is { } origin && On(i, () => isArchive ? ArchiveWriter.CanKeep(origin) : PdfWriter.CanKeep(origin))
                ? new(new KeptPage(origin), 0)
                : Draw(i, _first);
        }
        return pages;
    }

    private static T On<T>(int page, Func<T> action)
    {
        try
        {
            return action();
        }
        catch (DocumentException e)
        {
            throw DocumentException.OnPage(page, e);
        }
    }

    /// <summary>Weighs the pages that are kept. Costly, and needed only to reduce them.</summary>
    private void Weigh()
    {
        if (_isWeighed) return;
        _isWeighed = true;
        var pages = Originals;
        var kept = Enumerable.Range(0, pages.Length).Where(i => pages[i].Page is KeptPage);
        foreach (var file in kept.GroupBy(i => ((KeptPage)pages[i].Page).Origin.Document))
        {
            int[] members = [.. file];
            long[] alone = [.. members.Select(i => Measure([pages[i].Page]))];
            // The pages of a file share their fonts: each one alone seems heavier than it is.
            var together = members.Length == 1 ? alone[0] : Measure([.. members.Select(i => pages[i].Page)]);
            var share = Math.Min(1, (double)together / alone.Sum());
            for (var i = 0; i < members.Length; i++) pages[members[i]] = pages[members[i]] with { Bytes = (long)(alone[i] * share) };
        }
    }

    private long Measure(PdfPage[] pages)
    {
        var output = new BoundedOutput(0);
        PdfWriter.Write(pages, output, cancellation);
        return output.Length;
    }
}
