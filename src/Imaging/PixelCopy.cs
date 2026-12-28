using SkiaSharp;

namespace PrinterApp.Imaging;

/// <summary>An image as the encoders read it.</summary>
internal static class PixelCopy
{
    public static SKBitmap Of(PixelImage image) => image.Format == PixelFormat.Gray8 ? CopyGray(image) : WidenColor(image);

    private static SKBitmap CopyGray(PixelImage image)
    {
        var bitmap = Create(image, SKColorType.Gray8);
        var target = bitmap.GetPixelSpan();
        for (var y = 0; y < image.Height; y++) image.Line(y).CopyTo(target[(y * bitmap.RowBytes)..]);
        return bitmap;
    }

    /// <summary>The library reads color pixels by four bytes only.</summary>
    private static SKBitmap WidenColor(PixelImage image)
    {
        var bitmap = Create(image, SKColorType.Rgb888x);
        var target = bitmap.GetPixelSpan();
        for (var y = 0; y < image.Height; y++)
        {
            var line = image.Line(y);
            var wide = target.Slice(y * bitmap.RowBytes, image.Width * 4);
            for (int from = 0, to = 0; to < wide.Length; from += 3, to += 4)
            {
                wide[to + 3] = byte.MaxValue;
                line.Slice(from, 3).CopyTo(wide[to..]);
            }
        }
        return bitmap;
    }

    private static SKBitmap Create(PixelImage image, SKColorType type) =>
        new(new SKImageInfo(image.Width, image.Height, type, SKAlphaType.Opaque));
}
