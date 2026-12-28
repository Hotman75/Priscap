using SkiaSharp;

namespace PrinterApp.Documents.Tests.Making;

internal static class ImageDocuments
{
    /// <summary>All eight are seen the same way: 64 x 48, red at the top left, blue at the top right, a black foot.</summary>
    public static byte[] Oriented(int orientation)
    {
        const int Width = 64;
        const int Height = 48;
        var swapped = orientation >= 5;
        using var bitmap = new SKBitmap(swapped ? Height : Width, swapped ? Width : Height);
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var (u, v) = orientation switch
                {
                    1 => (x, y),
                    2 => (Width - 1 - x, y),
                    3 => (Width - 1 - x, Height - 1 - y),
                    4 => (x, Height - 1 - y),
                    5 => (y, x),
                    6 => (y, Width - 1 - x),
                    7 => (Height - 1 - y, Width - 1 - x),
                    _ => (Height - 1 - y, x),
                };
                bitmap.SetPixel(u, v, Seen(x, y));
            }
        return ExifBlock.AddTo(Encode(bitmap, SKEncodedImageFormat.Jpeg, 92), orientation, 96);

        static SKColor Seen(int x, int y) =>
            y >= 32 && x is >= 16 and < 40 ? SKColors.Black
            : y < 16 && x < 32 ? SKColors.Red
            : y < 24 && x >= 48 ? SKColors.Blue
            : new SKColor((byte)(200 + x / 2), 220, (byte)(180 + y));
    }

    /// <summary>A disc whose opacity grows from left to right.</summary>
    public static byte[] Transparent() =>
        PngFile.Write(64, 64, 8, PngFile.Rgba, y => [.. Enumerable.Range(0, 64).SelectMany(x =>
            (byte[])[200, 0, 100, (x - 31.5) * (x - 31.5) + (y - 31.5) * (y - 31.5) < 900 ? (byte)(x * 4) : (byte)0])], dpi: 96);

    public static byte[] SixteenBits() =>
        PngFile.Write(64, 32, 16, PngFile.Rgb, y => [.. Enumerable.Range(0, 64).SelectMany(x =>
            (byte[])[(byte)(x * 4), 0x80, (byte)(y * 8), 0x40, (byte)(255 - x * 4), 0xC0])], dpi: 96);

    public static byte[] Gray() => PngFile.Write(64, 32, 8, PngFile.Gray, y => [.. Enumerable.Range(0, 64).Select(x => (byte)(y < 16 ? x * 4 : x / 8 * 36))], dpi: 96);

    public static byte[] OnePixel() => PngFile.Write(1, 1, 8, PngFile.Rgb, _ => [255, 0, 0]);

    public static byte[] VeryLong() => PngFile.Write(6000, 4, 8, PngFile.Gray, y => [.. Enumerable.Range(0, 6000).Select(x => (byte)(x / 500 % 2 == 0 ? 0 : 60 * y))]);

    public static byte[] FineRings() => PngFile.Write(512, 512, 8, PngFile.Gray, y => [.. Enumerable.Range(0, 512).Select(x => Rings.At(x, y, 512))], dpi: 300);

    public static byte[] Cmyk() => CmykJpeg.Write(4,
    [
        (255, 0, 0, 0), (0, 255, 0, 0), (0, 0, 255, 0), (0, 0, 0, 255),
        (255, 255, 0, 0), (0, 255, 255, 0), (255, 0, 255, 0), (0, 0, 0, 0),
        (128, 0, 0, 0), (0, 128, 0, 0), (0, 0, 128, 0), (0, 0, 0, 128),
    ]);

    /// <summary>The same numbers as in sRGB would be duller: this file holds the wider colors of Adobe RGB.</summary>
    public static byte[] AdobeRgb()
    {
        using var space = SKColorSpace.CreateRgb(SKColorSpaceTransferFn.TwoDotTwo, SKColorSpaceXyz.AdobeRgb);
        using var bitmap = new SKBitmap(new SKImageInfo(48, 16, SKColorType.Rgba8888, SKAlphaType.Opaque, space));
        var pixels = bitmap.GetPixelSpan();
        for (var i = 0; i < 48 * 16; i++)
        {
            byte[] color = (i % 48 / 16) switch { 0 => [180, 100, 80, 255], 1 => [100, 180, 80, 255], _ => [128, 128, 128, 255] };
            color.CopyTo(pixels[(i * 4)..]);
        }
        return Encode(bitmap, SKEncodedImageFormat.Png, 100);
    }

    public static byte[] WebP()
    {
        using var bitmap = new SKBitmap(64, 32);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = new SKColor(0, 90, 200) })
        {
            canvas.Clear(SKColors.Transparent);
            canvas.DrawRect(8, 8, 32, 16, paint);
        }
        using var pixels = bitmap.PeekPixels();
        using var data = pixels.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossless, 100));
        return data!.ToArray();
    }

    public static byte[] Bmp() => SimpleImageFiles.Bmp(30, 20, 200, (x, y) => y < 6 ? ((byte)255, (byte)0, (byte)0) : x < 10 ? ((byte)0, (byte)0, (byte)255) : ((byte)240, (byte)240, (byte)200));

    public static byte[] Gif() => SimpleImageFiles.AnimatedGif(24, (x, y) => x == y || x + y == 23 ? 3 : y < 8 ? 1 : x < 8 ? 2 : 0, (_, _) => 3);

    public static byte[] Photo(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        using var paint = new SKPaint { Shader = SKShader.CreateLinearGradient(default, new(width, height), [SKColors.SteelBlue, SKColors.Orange], SKShaderTileMode.Clamp) };
        canvas.DrawPaint(paint);
        return Encode(bitmap, SKEncodedImageFormat.Jpeg, 90);
    }

    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format, int quality)
    {
        using var data = bitmap.Encode(format, quality);
        return data.ToArray();
    }
}
