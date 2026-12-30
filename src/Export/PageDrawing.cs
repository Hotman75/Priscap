using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Imaging;

namespace PrinterApp.Export;

/// <summary>A page as a picture, on white.</summary>
public static class PageDrawing
{
    /// <summary>For a page which is not a picture: letters are then as clean as those of a printer.</summary>
    private const int DefaultResolution = 300;

    /// <summary>An A4 page at 600 pixels per inch has 35 million of them. Beyond, the page is drawn less finely.</summary>
    private const double MaximumPixels = 50_000_000;

    /// <param name="highest">In pixels per inch. A picture is never enlarged, except up to <paramref name="lowest"/>.</param>
    /// <exception cref="DocumentException"/>
    public static (PixelImage Image, double Resolution) Draw(IOpenDocument document, int page, int highest, CancellationToken cancellation, int lowest = 0)
    {
        ArgumentNullException.ThrowIfNull(document);
        var size = document.GetPageSize(page);
        var resolution = FindResolution(size, Math.Max(lowest, Math.Min(highest, document.GetResolution(page) ?? DefaultResolution)));
        var (width, height) = (CountPixels(size.Width, resolution), CountPixels(size.Height, resolution));
        var image = PixelImage.Create(width, height, PixelFormat.Rgb24);
        image.Pixels.Span.Fill(byte.MaxValue);
        // To the whole pixel on each side: otherwise a white line could show along an edge.
        var toTarget = Matrix3x2.CreateScale((float)(width / size.Width), (float)(height / size.Height));
        document.DrawPage(page, image, toTarget, new(0, 0, width, height), cancellation);
        return (WithoutUselessColor(image), resolution);
    }

    internal static byte[] ToJpeg(IOpenDocument document, int page, PictureQuality quality, CancellationToken cancellation)
    {
        var (image, resolution) = Draw(document, page, quality.Resolution, cancellation);
        var file = new MemoryStream();
        JpegEncoder.Encode(image, new(Math.Clamp((int)Math.Round(resolution), 1, ushort.MaxValue), quality.Quality), file);
        return file.ToArray();
    }

    /// <summary>Not rounded: a picture then keeps each of its pixels.</summary>
    private static double FindResolution(PageSize size, double wanted)
    {
        var square = size.Width / 72 * (size.Height / 72);
        var longest = Math.Max(size.Width, size.Height) / 72;
        var highest = Math.Min(Math.Sqrt(MaximumPixels / square), (JpegEncoder.MaximumSide - 1) / longest);
        return Math.Max(1, Math.Min(wanted, highest));
    }

    private static int CountPixels(double points, double resolution) => Math.Max(1, (int)Math.Round(points / 72 * resolution));

    /// <summary>A page without color weighs less in gray, and prints with black ink alone.</summary>
    private static PixelImage WithoutUselessColor(PixelImage image)
    {
        var color = image.Pixels.Span;
        for (var i = 0; i < color.Length; i += 3)
            if (color[i] != color[i + 1] || color[i] != color[i + 2]) return image;
        var gray = PixelImage.Create(image.Width, image.Height, PixelFormat.Gray8);
        var target = gray.Pixels.Span;
        for (var i = 0; i < target.Length; i++) target[i] = color[i * 3];
        return gray;
    }
}
