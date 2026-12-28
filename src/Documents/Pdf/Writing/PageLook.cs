using System.Numerics;
using PrinterApp.Documents.Pdf.Native;
using PrinterApp.Imaging;

namespace PrinterApp.Documents.Pdf.Writing;

/// <summary>
/// A page leaves behind what its file says for all pages, such as the layers that are hidden: taken alone, it could
/// show what nobody was meant to see. PDFium does not tell, so the page is drawn both ways.
/// </summary>
internal static class PageLook
{
    private const double MaximumPixels = 1_000_000;

    /// <summary>Under this, from 0 to 255, two pixels are the same but for a rounding.</summary>
    private const int Tolerance = 8;

    /// <exception cref="DocumentException"/>
    public static bool StaysTheSame(PdfDocument document, int page, CancellationToken cancellation)
    {
        using var alone = PdfDocument.Open(Extract(document, page, cancellation), null, cancellation);
        var size = document.GetPageSize(page);
        var scale = Math.Min(1, Math.Sqrt(MaximumPixels / (size.Width * size.Height)));
        var expected = Draw(document, page, size, scale, cancellation).Pixels.Span;
        var actual = Draw(alone, 0, size, scale, cancellation).Pixels.Span;
        for (var i = 0; i < expected.Length; i++)
            if (Math.Abs(expected[i] - actual[i]) > Tolerance) return false;
        return true;
    }

    private static MemoryStream Extract(PdfDocument document, int page, CancellationToken cancellation)
    {
        document.PrepareCopy(page);
        var file = new MemoryStream();
        using (PdfiumLibrary.Enter())
        {
            using var alone = new PdfiumNewDocumentHandle();
            document.CopyPages([page], alone, 0);
            PdfOutput.Save(alone, file, cancellation);
        }
        file.Position = 0;
        return file;
    }

    private static PixelImage Draw(PdfDocument document, int page, PageSize size, double scale, CancellationToken cancellation)
    {
        var image = PixelImage.Create(Count(size.Width), Count(size.Height), PixelFormat.Rgb24);
        image.Pixels.Span.Fill(byte.MaxValue);
        document.DrawPage(page, image, Matrix3x2.CreateScale((float)scale), new(0, 0, image.Width, image.Height), cancellation);
        return image;

        int Count(double points) => Math.Max(1, (int)Math.Ceiling(points * scale));
    }
}
