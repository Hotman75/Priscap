using PrinterApp.Imaging;

namespace PrinterApp.Documents.Drawing;

/// <summary>The pixels of a target that a page covers.</summary>
internal sealed class PageArea
{
    private readonly Affine _toPage;
    private readonly double _pageWidth;
    private readonly double _pageHeight;

    private PageArea(PixelSpan columns, PixelSpan lines, Affine toPage, double pageWidth, double pageHeight) =>
        (Columns, Lines, _toPage, _pageWidth, _pageHeight) = (columns, lines, toPage, pageWidth, pageHeight);

    public PixelSpan Columns { get; }
    public PixelSpan Lines { get; }

    /// <returns>Null when there is nothing to draw.</returns>
    public static PageArea? Find(PixelImage target, PixelRectangle clip, Affine toTarget, double pageWidth, double pageHeight)
    {
        if (toTarget.Invert() is not { } toPage) return null;
        (double X, double Y)[] corners =
            [toTarget.Apply(0, 0), toTarget.Apply(pageWidth, 0), toTarget.Apply(0, pageHeight), toTarget.Apply(pageWidth, pageHeight)];
        var columns = Clip(clip.X, clip.Width, target.Width).And(Around(corners.Min(c => c.X), corners.Max(c => c.X)));
        var lines = Clip(clip.Y, clip.Height, target.Height).And(Around(corners.Min(c => c.Y), corners.Max(c => c.Y)));
        return columns.Length > 0 && lines.Length > 0 ? new(columns, lines, toPage, pageWidth, pageHeight) : null;
    }

    public PixelSpan On(int line)
    {
        var y = line + 0.5;
        return Columns
            .Where(_toPage.A, _toPage.C * y + _toPage.E, _pageWidth)
            .And(Columns.Where(_toPage.B, _toPage.D * y + _toPage.F, _pageHeight));
    }

    private static PixelSpan Clip(int start, int length, int limit) =>
        new(Math.Clamp(start, 0, limit), (int)Math.Clamp((long)start + length, 0, limit));

    private static PixelSpan Around(double minimum, double maximum) =>
        new((int)Math.Clamp(Math.Floor(minimum), 0, int.MaxValue), (int)Math.Clamp(Math.Ceiling(maximum), 0, int.MaxValue));
}
