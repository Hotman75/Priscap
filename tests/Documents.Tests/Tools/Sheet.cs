using System.Numerics;
using PrinterApp.Imaging;

namespace PrinterApp.Documents.Tests.Tools;

internal static class Sheet
{
    public static PixelImage Blank(int width, int height, PixelFormat format = PixelFormat.Rgb24)
    {
        var image = PixelImage.Create(width, height, format);
        image.Pixels.Span.Fill(255);
        return image;
    }

    public static PixelRectangle Whole(this PixelImage image) => new(0, 0, image.Width, image.Height);

    /// <summary>The whole page, on white.</summary>
    public static PixelImage Draw(this IOpenDocument document, int page, double dpi, PixelFormat format = PixelFormat.Rgb24)
    {
        var size = document.GetPageSize(page);
        var image = Blank(Pixels(size.Width), Pixels(size.Height), format);
        document.DrawPage(page, image, Matrix3x2.CreateScale((float)(dpi / 72)), image.Whole(), TestContext.Current.CancellationToken);
        return image;

        int Pixels(double points) => Math.Max(1, (int)Math.Round(points * dpi / 72));
    }

    public static (byte R, byte G, byte B) At(this PixelImage image, int x, int y)
    {
        var pixel = image.Line(y).Slice(x * image.BytesPerPixel, image.BytesPerPixel);
        return image.Format == PixelFormat.Gray8 ? (pixel[0], pixel[0], pixel[0]) : (pixel[0], pixel[1], pixel[2]);
    }

    public static void AssertSame(PixelImage expected, PixelImage actual)
    {
        Assert.Equal((expected.Width, expected.Height, expected.Format), (actual.Width, actual.Height, actual.Format));
        var a = expected.Pixels.Span;
        var b = actual.Pixels.Span;
        var first = a.CommonPrefixLength(b);
        if (first == a.Length) return;
        var (different, worst) = (0, 0);
        for (var i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i]) different++;
            worst = Math.Max(worst, Math.Abs(a[i] - b[i]));
        }
        Assert.Fail($"{different} of {a.Length} values differ, by {worst} at most; first at x {first % expected.BytesPerLine / expected.BytesPerPixel}, y {first / expected.BytesPerLine}.");
    }
}
