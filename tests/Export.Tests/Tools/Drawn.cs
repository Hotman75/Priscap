using PrinterApp.Documents;
using PrinterApp.Export.Texts;
using PrinterApp.Imaging;
using SkiaSharp;

namespace PrinterApp.Export.Tests.Tools;

/// <summary>An A4 page drawn with real letters at 300 dpi, a bit blurred and dirty as a scan, with the words that text recognition would find.</summary>
internal sealed class Drawn : IDisposable
{
    private const float Scale = 300 / 72f;
    private const int Paper = 235;
    private static readonly SKColor Ink = new(45, 45, 45);

    private readonly SKBitmap _page = new((int)(Typed.Page.Width * Scale), (int)(Typed.Page.Height * Scale), SKColorType.Gray8, SKAlphaType.Opaque);
    private readonly SKCanvas _canvas;
    private readonly string _family;
    private readonly List<PageWord> _words = [];

    public Drawn(string family = "Arial")
    {
        using var found = SKTypeface.FromFamilyName(family);
        Assert.SkipUnless(found.FamilyName == family, $"{family} is not installed.");
        _family = family;
        _canvas = new(_page);
        _canvas.Clear(new SKColor(Paper, Paper, Paper));
    }

    /// <param name="left">In points, as the foot and the size.</param>
    public Drawn Line(string text, float left, float foot, float size = 11, bool isBold = false)
    {
        using var face = SKTypeface.FromFamilyName(_family, isBold ? SKFontStyle.Bold : SKFontStyle.Normal);
        using var font = new SKFont(face, size * Scale);
        using var paint = new SKPaint { Color = Ink, IsAntialias = true };
        font.MeasureText(text, out var line);
        foreach (var word in text.Split(' '))
        {
            var width = font.MeasureText(word, out var box);
            var (x, y) = (left * Scale, foot * Scale);
            _canvas.DrawText(word, x, y, SKTextAlign.Left, font, paint);
            _words.Add(new(word, At(x + box.Left, y + line.Bottom), At(x + box.Right, y + line.Bottom), At(x + box.Left, y + line.Top)));
            left += (width + font.MeasureText(" ")) / Scale;
        }
        return this;
    }

    /// <summary>A mark that text recognition leaves out.</summary>
    /// <param name="x">The middle, in points, as all the rest.</param>
    public Drawn Mark(float x, float y, float width, float? height = null, bool isRound = true, bool isHollow = false)
    {
        using var paint = new SKPaint { Color = Ink, IsAntialias = true, IsStroke = isHollow, StrokeWidth = 0.7f * Scale };
        var tall = height ?? width;
        var box = SKRect.Create((x - width / 2) * Scale, (y - tall / 2) * Scale, width * Scale, tall * Scale);
        if (isRound) _canvas.DrawOval(box, paint);
        else _canvas.DrawRect(box, paint);
        return this;
    }

    public IReadOnlyList<PageWord> See(PixelFormat format = PixelFormat.Gray8) => WordLook.See(Scan(format), _words);

    /// <summary>A sheet of the size of the page, for the file that the words go to.</summary>
    public static byte[] Blank()
    {
        const int resolution = 200;
        var image = PixelImage.Create((int)(Typed.Page.Width / 72 * resolution), (int)(Typed.Page.Height / 72 * resolution), PixelFormat.Gray8);
        image.Pixels.Span.Fill(Paper);
        var file = new MemoryStream();
        JpegEncoder.Encode(image, new(resolution, 90), file);
        return file.ToArray();
    }

    public void Dispose()
    {
        _canvas.Dispose();
        _page.Dispose();
    }

    private PixelImage Scan(PixelFormat format)
    {
        _canvas.Flush();
        using var soft = new SKBitmap(_page.Info);
        using (var canvas = new SKCanvas(soft))
        using (var blur = SKImageFilter.CreateBlur(0.8f, 0.8f, SKShaderTileMode.Clamp))
        using (var paint = new SKPaint { ImageFilter = blur })
            canvas.DrawBitmap(_page, 0, 0, SKSamplingOptions.Default, paint);
        var image = PixelImage.Create(soft.Width, soft.Height, format);
        var dirt = new Random(5);
        var pixels = soft.GetPixelSpan();
        for (var y = 0; y < soft.Height; y++)
        {
            var line = image.Line(y);
            for (var x = 0; x < soft.Width; x++)
                line.Slice(x * image.BytesPerPixel, image.BytesPerPixel).Fill((byte)Math.Clamp(pixels[y * soft.RowBytes + x] + dirt.Next(-9, 10), 0, 255));
        }
        return image;
    }

    private PagePoint At(float x, float y) => new(x / _page.Width, y / _page.Height);
}
