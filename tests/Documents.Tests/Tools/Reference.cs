using PrinterApp.Imaging;
using PrinterApp.Tests;
using SkiaSharp;

namespace PrinterApp.Documents.Tests.Tools;

/// <summary>
/// The expected drawings, compared pixel by pixel. To accept a new drawing: set UPDATE_DOCUMENT_REFERENCES to
/// 1, run the tests, then look at each changed image before committing it. A wrong reference hides a defect.
/// </summary>
internal static class Reference
{
    private const string UpdateVariable = "UPDATE_DOCUMENT_REFERENCES";

    public static void Check(PixelImage actual, string name, string set = "documents")
    {
        var path = Path.Combine(SourceTree.Root, "tests", "Fixtures", set, "references", name + ".png");
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1") Write(actual, path);
        Sheet.AssertSame(Read(path, actual.Format), actual);
    }

    public static void Write(PixelImage image, string path)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        var pixels = bitmap.GetPixelSpan();
        for (var i = 0; i < image.Width * image.Height; i++)
        {
            var (r, g, b) = image.At(i % image.Width, i / image.Width);
            (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2], pixels[i * 4 + 3]) = (r, g, b, 255);
        }
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
    }

    private static PixelImage Read(string path, PixelFormat format)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("No reference for this drawing.", path);
        using var bitmap = SKBitmap.Decode(path, SKBitmap.DecodeBounds(path).WithColorType(SKColorType.Rgba8888).WithAlphaType(SKAlphaType.Opaque));
        var image = PixelImage.Create(bitmap.Width, bitmap.Height, format);
        var pixels = bitmap.GetPixelSpan();
        var result = image.Pixels.Span;
        for (var i = 0; i < bitmap.Width * bitmap.Height; i++) pixels.Slice(i * 4, image.BytesPerPixel).CopyTo(result[(i * image.BytesPerPixel)..]);
        return image;
    }
}
