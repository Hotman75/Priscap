using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Imaging;

namespace PrinterApp.Layout;

/// <summary>Draws a side of a sheet, for the preview, the printer and the export alike: only the resolution differs.</summary>
public static class SideRenderer
{
    /// <summary>In lines. A picture cut by the edge of a band is smoothed differently there: most often, this keeps the cut out of it.</summary>
    private const int Overlap = 8;

    /// <summary>The whole side.</summary>
    public static PixelImage Draw(IOpenDocument document, SheetFormat format, SheetSide side, double dotsPerInch, PixelFormat pixels, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(side);
        CheckResolution(dotsPerInch);
        var (width, height) = format.PixelsAt(dotsPerInch);
        var image = PixelImage.Create(width, height, pixels);
        DrawLines(document, side, dotsPerInch, image, 0, cancellation);
        return image;
    }

    /// <summary>Some lines of the side, for a sheet too large to hold in memory. Whatever the target held is erased.</summary>
    /// <param name="firstLine">The line of the sheet that comes first in <paramref name="target"/>.</param>
    public static void DrawBand(IOpenDocument document, SheetSide side, double dotsPerInch, PixelImage target, int firstLine, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(side);
        ArgumentNullException.ThrowIfNull(target);
        CheckResolution(dotsPerInch);
        ArgumentOutOfRangeException.ThrowIfNegative(firstLine);
        var wide = PixelImage.Create(target.Width, target.Height + 2 * Overlap, target.Format);
        DrawLines(document, side, dotsPerInch, wide, firstLine - Overlap, cancellation);
        wide.Pixels.Span.Slice(Overlap * target.BytesPerLine, target.Pixels.Length).CopyTo(target.Pixels.Span);
    }

    private static void DrawLines(IOpenDocument document, SheetSide side, double dotsPerInch, PixelImage target, int firstLine, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        target.Pixels.Span.Fill(255);
        var scale = dotsPerInch / SheetFormat.PointsPerInch;
        foreach (var page in side.Pages)
        {
            cancellation.ThrowIfCancellationRequested();
            if (Pixels(page.Visible, scale, target, firstLine) is not { } clip) continue;
            try
            {
                document.DrawPage(page.PageIndex, target, ToPixels(page.ToSheet, scale, firstLine), clip, cancellation);
            }
            catch (DocumentException ex) when (ex.PageIndex is null)
            {
                throw DocumentException.OnPage(page.PageIndex, ex);
            }
        }
    }

    /// <summary>
    /// The position is rounded to a fraction of a pixel that a float holds exactly on any sheet: the edges of
    /// the page then fall on the same pixels whatever the band.
    /// </summary>
    private static Matrix3x2 ToPixels(Matrix3x2 toSheet, double scale, int firstLine)
    {
        return new(
            (float)(toSheet.M11 * scale), (float)(toSheet.M12 * scale), (float)(toSheet.M21 * scale), (float)(toSheet.M22 * scale),
            (float)Position(toSheet.M31), (float)(Position(toSheet.M32) - firstLine));

        double Position(float points) => Math.Round(points * scale * 128) / 128;
    }

    /// <summary>The pixels whose center is inside. Null when there is none.</summary>
    private static PixelRectangle? Pixels(Area area, double scale, PixelImage target, int firstLine)
    {
        var (left, right) = (Edge(area.Left, 0, target.Width), Edge(area.Right, 0, target.Width));
        var (top, bottom) = (Edge(area.Top, firstLine, target.Height), Edge(area.Bottom, firstLine, target.Height));
        return right > left && bottom > top ? new(left, top, right - left, bottom - top) : null;

        int Edge(double points, int first, int limit) => (int)Math.Clamp(Math.Ceiling(points * scale - 0.5) - first, 0, limit);
    }

    private static void CheckResolution(double dotsPerInch)
    {
        if (!double.IsFinite(dotsPerInch) || dotsPerInch <= 0) throw new ArgumentOutOfRangeException(nameof(dotsPerInch));
    }
}
