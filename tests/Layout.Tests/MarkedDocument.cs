using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Imaging;
using SkiaSharp;

namespace PrinterApp.Layout.Tests;

/// <summary>
/// Pages that show how they were laid: a red frame on the edge, a blue corner at the top left, and one black
/// square for each page number, from left to right.
/// </summary>
internal sealed class MarkedDocument(params PageSize[] pages) : IOpenDocument
{
    public static PageSize A4 { get; } = new(595.276, 841.89);

    public static PageSize A4Landscape { get; } = new(A4.Height, A4.Width);

    public int PageCount => pages.Length;

    public static MarkedDocument Same(int count, PageSize size) => new([.. Enumerable.Repeat(size, count)]);

    public PageSize GetPageSize(int pageIndex) => pages[pageIndex];

    public void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default)
    {
        var info = new SKImageInfo(target.Width, target.Height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var bitmap = new SKBitmap(info);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        canvas.ClipRect(SKRect.Create(clip.X, clip.Y, clip.Width, clip.Height));
        canvas.SetMatrix(new SKMatrix(toTarget.M11, toTarget.M21, toTarget.M31, toTarget.M12, toTarget.M22, toTarget.M32, 0, 0, 1));
        Paint(canvas, pageIndex);
        canvas.Flush();

        var drawn = bitmap.GetPixelSpan();
        for (var y = clip.Y; y < clip.Y + clip.Height; y++)
            for (var x = clip.X; x < clip.X + clip.Width; x++)
                drawn.Slice((y * target.Width + x) * 4, target.BytesPerPixel).CopyTo(target.Line(y)[(x * target.BytesPerPixel)..]);
    }

    public void Dispose()
    {
    }

    private void Paint(SKCanvas canvas, int pageIndex)
    {
        var (width, height) = ((float)pages[pageIndex].Width, (float)pages[pageIndex].Height);
        using var paint = new SKPaint { IsAntialias = false, Color = SKColors.Red };
        const float line = 12;
        canvas.DrawRect(0, 0, width, line, paint);
        canvas.DrawRect(0, height - line, width, line, paint);
        canvas.DrawRect(0, 0, line, height, paint);
        canvas.DrawRect(width - line, 0, line, height, paint);
        paint.Color = SKColors.Blue;
        canvas.DrawRect(line, line, 90, 90, paint);
        paint.Color = SKColors.Black;
        for (var i = 0; i <= pageIndex; i++) canvas.DrawRect(60 + i % 6 * 80, height / 2 + i / 6 * 80, 50, 50, paint);
    }
}
