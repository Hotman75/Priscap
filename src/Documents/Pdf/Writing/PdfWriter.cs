using PrinterApp.Documents.Images;
using PrinterApp.Documents.Pdf.Native;

namespace PrinterApp.Documents.Pdf.Writing;

/// <summary>Writes PDF files. Nothing in them tells which files the pages come from.</summary>
public static class PdfWriter
{
    /// <summary>Enough for a box to be exact to a hundredth of a point on the longest page.</summary>
    private const int CropSteps = 1 << 24;

    /// <summary>
    /// Whether a page comes with its text: words read on it would be found twice. Some scanners make PDF files
    /// of mere pictures, which have none.
    /// </summary>
    /// <exception cref="DocumentException"/>
    public static bool HasOwnText(PdfPage page) =>
        page is KeptPage { Origin: { Document: PdfDocument document } origin } && document.HasText(origin.Page);

    /// <summary>
    /// Whether a page can be written without being drawn. A picture that was cropped cannot: what was taken out
    /// would still be in the file.
    /// </summary>
    /// <remarks>What is cropped out of a PDF page is hidden, not erased.</remarks>
    /// <exception cref="DocumentException"/>
    public static bool CanKeep(PageOrigin origin)
    {
        ArgumentNullException.ThrowIfNull(origin);
        return origin.Document switch
        {
            PdfDocument => true,
            ImageDocument image => origin.Crop is null && image.ReadJpeg() is not null,
            _ => false,
        };
    }

    /// <summary>
    /// Whether a page that can be kept still looks the same once out of its file. Costly, and useless when the
    /// whole file is copied.
    /// </summary>
    /// <exception cref="DocumentException"/>
    public static bool StaysTheSame(PageOrigin origin, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(origin);
        return origin.Document is not PdfDocument document || PageLook.StaysTheSame(document, origin.Page, cancellation);
    }

    /// <summary>When the pages are all those of one PDF, untouched and in their order: the file itself is copied.</summary>
    public static bool IsWholeFile(IReadOnlyList<PdfPage> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        return pages.Count > 0 && WholeFile(pages) is not null;
    }

    /// <param name="output">Left open. Nothing is written to it before every page is ready.</param>
    /// <exception cref="DocumentException">A page cannot be read.</exception>
    /// <exception cref="IOException">The output cannot be written.</exception>
    public static void Write(IReadOnlyList<PdfPage> pages, Stream output, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfZero(pages.Count, nameof(pages));
        if (WholeFile(pages) is { } whole)
        {
            whole.CopyFile(output, cancellation);
            return;
        }
        PdfiumNewDocumentHandle document;
        using (PdfiumLibrary.Enter()) document = new();
        using (document)
        {
            AddAll(pages, document, cancellation);
            // Through a file of its own: a slow output would keep every other PDF waiting.
            using var ready = TemporaryFile.Create();
            using (PdfiumLibrary.Enter()) PdfOutput.Save(document, ready, cancellation);
            ready.Position = 0;
            CopyTo(ready, output, cancellation);
        }
    }

    private static void CopyTo(Stream ready, Stream output, CancellationToken cancellation)
    {
        var buffer = new byte[256 * 1024];
        for (int count; (count = ready.Read(buffer)) > 0;)
        {
            cancellation.ThrowIfCancellationRequested();
            output.Write(buffer.AsSpan(0, count));
        }
    }

    private static PdfDocument? WholeFile(IReadOnlyList<PdfPage> pages)
    {
        if (pages[0] is not KeptPage { Origin.Document: PdfDocument first } || first.PageCount != pages.Count) return null;
        for (var i = 0; i < pages.Count; i++)
            if (pages[i] is not KeptPage { Words.Count: 0, Origin: { Turns: 0, Crop: null } origin } || origin.Document != first || origin.Page != i) return null;
        return first;
    }

    /// <summary>File by file first, as the pages of a file share their fonts, then in the right order.</summary>
    private static unsafe void AddAll(IReadOnlyList<PdfPage> pages, PdfiumNewDocumentHandle document, CancellationToken cancellation)
    {
        var places = new int[pages.Count];
        var count = 0;
        foreach (var group in Enumerable.Range(0, pages.Count).GroupBy(i => pages[i] is KeptPage { Origin.Document: PdfDocument file } ? file : null))
        {
            cancellation.ThrowIfCancellationRequested();
            if (group.Key is { } source)
            {
                int[] members = [.. group];
                foreach (var i in members)
                {
                    cancellation.ThrowIfCancellationRequested();
                    On(i, () => source.PrepareCopy(Origin(i).Page));
                }
                using (PdfiumLibrary.Enter()) source.CopyPages([.. members.Select(i => Origin(i).Page)], document, count);
                foreach (var i in members)
                {
                    places[i] = count++;
                    On(i, () =>
                    {
                        using (PdfiumLibrary.Enter()) Lay(document, places[i], Origin(i));
                    });
                }
                continue;
            }
            foreach (var i in group)
            {
                cancellation.ThrowIfCancellationRequested();
                On(i, () => AddPicture(document, count, pages[i]));
                places[i] = count++;
            }
        }
        AddWords(pages, places, document, cancellation);
        if (Enumerable.Range(0, count).SequenceEqual(places)) return;
        using (PdfiumLibrary.Enter())
            fixed (int* first = places)
                if (Pdfium.MovePages(document, first, new((nuint)count), 0) == 0) throw new InvalidOperationException("The pages could not be put in order.");

        PageOrigin Origin(int i) => ((KeptPage)pages[i]).Origin;

        static void On(int page, Action action)
        {
            try
            {
                action();
            }
            catch (DocumentException e)
            {
                throw DocumentException.OnPage(page, e);
            }
        }
    }

    private static void AddWords(IReadOnlyList<PdfPage> pages, int[] places, PdfiumNewDocumentHandle document, CancellationToken cancellation)
    {
        if (pages.All(p => p.Words.Count == 0)) return;
        PdfWords words;
        using (PdfiumLibrary.Enter()) words = new(document, pages);
        try
        {
            for (var i = 0; i < pages.Count; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                if (pages[i].Words.Count == 0) continue;
                // One page at a time: what is shown on the screen is drawn in between.
                using (PdfiumLibrary.Enter()) words.Lay(places[i], pages[i].Words);
            }
        }
        finally
        {
            using (PdfiumLibrary.Enter()) words.Dispose();
        }
    }

    private static void AddPicture(PdfiumNewDocumentHandle document, int at, PdfPage page)
    {
        switch (page)
        {
            case PicturePage picture:
                using (PdfiumLibrary.Enter()) PdfPictures.Add(document, at, picture.Size, picture.Jpeg, new(1, 0, 0, 1, 0, 0));
                break;
            case KeptPage { Origin: { Crop: null, Document: ImageDocument image } origin } when image.ReadJpeg() is { } jpeg:
                using (PdfiumLibrary.Enter()) PdfPictures.Add(document, at, image, jpeg, origin.Turns);
                break;
            default:
                throw new ArgumentException("This page has to be drawn first.", nameof(page));
        }
    }

    /// <summary>Called inside of the lock of the library.</summary>
    private static void Lay(PdfiumNewDocumentHandle document, int at, PageOrigin origin)
    {
        if (origin is { Turns: 0, Crop: null }) return;
        var page = Pdfium.LoadPage(document, at);
        if (page == 0) throw new DocumentException(DocumentError.Damaged);
        try
        {
            if (origin.Crop is { } crop)
            {
                // Through the page as it is seen: the file has its own rotation, and its own origin.
                var (x1, y1) = Find(crop.Left, crop.Top);
                var (x2, y2) = Find(crop.Left + crop.Width, crop.Top + crop.Height);
                Pdfium.SetCropBox(page, (float)Math.Min(x1, x2), (float)Math.Min(y1, y2), (float)Math.Max(x1, x2), (float)Math.Max(y1, y2));
            }
            if (origin.Turns != 0) Pdfium.SetPageTurns(page, (Pdfium.GetPageTurns(page) + origin.Turns) % 4);
        }
        finally
        {
            Pdfium.ClosePage(page);
        }

        (double X, double Y) Find(double x, double y)
        {
            if (Pdfium.ToPage(page, 0, 0, CropSteps, CropSteps, 0, (int)Math.Round(x * CropSteps), (int)Math.Round(y * CropSteps), out var pageX, out var pageY) == 0)
                throw new DocumentException(DocumentError.Damaged);
            return (pageX, pageY);
        }
    }
}
