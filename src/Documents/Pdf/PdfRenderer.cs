using System.Buffers;
using PrinterApp.Documents.Drawing;
using PrinterApp.Documents.Pdf.Native;
using PrinterApp.Imaging;

namespace PrinterApp.Documents.Pdf;

internal static class PdfRenderer
{
    /// <summary>
    /// 64 MB of colors at most, whatever the resolution. An A4 page at 300 dpi takes one band.
    /// </summary>
    private const int BandPixels = 16_000_000;

    /// <summary>
    /// The preview too is drawn as for printing: annotations and layers which are not meant for paper would
    /// otherwise be shown, then missing on the sheet, and the reverse.
    /// </summary>
    private const int Flags = PdfiumConstants.RenderAnnotations | PdfiumConstants.RenderForPrinting;

    public static void Draw(PdfiumPageHandle page, PixelImage target, Affine matrix, PageSize size, PageArea area, CancellationToken cancellation)
    {
        var placement = PdfPlacement.Of(matrix, size.Width, size.Height);
        var (left, width) = (area.Columns.Start, area.Columns.Length);
        var bandHeight = Math.Clamp(BandPixels / width, 1, area.Lines.Length);
        var buffer = ArrayPool<byte>.Shared.Rent(checked(width * bandHeight * BandPixel.Size));
        var drawing = false;
        try
        {
            page.Drawing.Wait(cancellation);
            drawing = true;
            for (var top = area.Lines.Start; top < area.Lines.End; top += bandHeight)
            {
                cancellation.ThrowIfCancellationRequested();
                var height = Math.Min(bandHeight, area.Lines.End - top);
                for (var y = 0; y < height; y++) BandPixel.Load(target.Line(top + y).Slice(left * target.BytesPerPixel, width * target.BytesPerPixel), Line(y), target.Format);
                if (placement is { } at) RenderBySteps(page, buffer, width, height, at with { Left = at.Left - left, Top = at.Top - top }, cancellation);
                else RenderAtOnce(page, buffer, width, height, matrix with { E = matrix.E - left, F = matrix.F - top });
                for (var y = 0; y < height; y++)
                {
                    var span = area.On(top + y);
                    if (span.Length == 0) continue;
                    BandPixel.Store(
                        Line(y).Slice((span.Start - left) * BandPixel.Size, span.Length * BandPixel.Size),
                        target.Line(top + y).Slice(span.Start * target.BytesPerPixel, span.Length * target.BytesPerPixel), target.Format);
                }
            }
        }
        finally
        {
            if (drawing) page.Drawing.Release();
            ArrayPool<byte>.Shared.Return(buffer);
        }

        Span<byte> Line(int y) => buffer.AsSpan(y * width * BandPixel.Size, width * BandPixel.Size);
    }

    /// <summary>Called inside of the lock of the library.</summary>
    public static unsafe void Render(PdfiumPageHandle page, byte* pixels, int width, int height, PdfiumMatrix matrix)
    {
        var bitmap = CreateBitmap(pixels, width, height);
        try
        {
            Pdfium.RenderPage(bitmap, page, matrix, new PdfiumRectangle(0, 0, width, height), Flags);
        }
        finally
        {
            Pdfium.DestroyBitmap(bitmap);
        }
    }

    /// <summary>Called inside of the lock of the library.</summary>
    public static unsafe nint CreateBitmap(byte* pixels, int width, int height)
    {
        var bitmap = Pdfium.CreateBitmap(width, height, PdfiumConstants.BitmapBgrx, pixels, width * BandPixel.Size);
        // The pixels are ours: only the few bytes that describe them can be missing.
        return bitmap != 0 ? bitmap : throw new DocumentException(DocumentError.TooLarge);
    }

    private static unsafe void RenderBySteps(PdfiumPageHandle page, byte[] buffer, int width, int height, PdfPlacement at, CancellationToken cancellation)
    {
        fixed (byte* pixels = buffer)
            if (!PdfSteps.Draw(page, pixels, width, height, at, Flags, cancellation)) throw new DocumentException(DocumentError.Damaged);
    }

    /// <summary>For slanted pages only, those that were straightened by hand: it cannot be interrupted.</summary>
    private static unsafe void RenderAtOnce(PdfiumPageHandle page, byte[] buffer, int width, int height, Affine matrix)
    {
        using (PdfiumLibrary.Enter())
            fixed (byte* pixels = buffer)
                Render(page, pixels, width, height, new((float)matrix.A, (float)matrix.B, (float)matrix.C, (float)matrix.D, (float)matrix.E, (float)matrix.F));
    }
}
