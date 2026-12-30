using PrinterApp.Documents;
using PrinterApp.Imaging;
using SkiaSharp;

namespace PrinterApp.TextEdit.Tests.Tools;

/// <summary>A sheet with text on it, seen by a scanner: a little soft, a little noisy, sometimes askew.</summary>
internal sealed class Paper : IDisposable
{
    private readonly SKBitmap _bitmap;
    private readonly SKCanvas _canvas;
    private readonly double _lean;

    /// <param name="lean">How much a line goes down, in pixels per pixel.</param>
    public Paper(int width = 1700, int height = 400, SKColor? color = null, double lean = 0)
    {
        _lean = lean;
        _bitmap = new(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        _canvas = new(_bitmap);
        _canvas.Clear(color ?? SKColors.White);
        _canvas.RotateRadians((float)Math.Atan(lean));
    }

    public List<PageWord> Words { get; } = [];

    /// <returns>Where the text ends.</returns>
    public float Write(string text, float x, float baseline, string family = "Arial", float size = 46, SKFontStyle? style = null, SKColor? color = null)
    {
        using var face = SKFontManager.Default.MatchFamily(family, style ?? SKFontStyle.Normal);
        using var font = new SKFont(face, size) { Subpixel = true, LinearMetrics = true, Hinting = SKFontHinting.None };
        using var paint = new SKPaint { Color = color ?? new SKColor(25, 25, 28), IsAntialias = true };
        foreach (var word in text.Split(' '))
        {
            _canvas.DrawText(word, x, baseline, SKTextAlign.Left, font, paint);
            var advance = font.MeasureText(word);
            Words.Add(new(word, At(x, baseline + size * 0.02f), At(x + advance, baseline + size * 0.02f), At(x, baseline - size * 0.74f)));
            x += advance + font.MeasureText(" ");
        }
        return x;
    }

    /// <param name="side">Where the text is, from <paramref name="x"/>: 0 starts there, 1 ends there, 0.5 is centered on it.</param>
    public void WriteAt(double side, string text, float x, float baseline, float size = 46, SKFontStyle? style = null)
    {
        using var face = SKFontManager.Default.MatchFamily("Arial", style ?? SKFontStyle.Normal);
        using var font = new SKFont(face, size) { Subpixel = true, LinearMetrics = true, Hinting = SKFontHinting.None };
        Write(text, x - (float)side * font.MeasureText(text), baseline, "Arial", size, style);
    }

    public void Rule(float x0, float y0, float x1, float y1)
    {
        using var paint = new SKPaint { Color = SKColors.Black, StrokeWidth = 4, IsAntialias = true };
        _canvas.DrawLine(x0, y0, x1, y1, paint);
    }

    public PixelImage Scan(bool noise = true)
    {
        _canvas.Flush();
        using var soft = new SKBitmap(_bitmap.Info);
        using (var canvas = new SKCanvas(soft))
        using (var blur = SKImageFilter.CreateBlur(0.7f, 0.7f, SKShaderTileMode.Clamp))
        using (var paint = new SKPaint { ImageFilter = blur })
        {
            canvas.DrawBitmap(_bitmap, 0, 0, SKSamplingOptions.Default, paint);
        }
        var random = new Random(7);
        var image = PixelImage.Create(soft.Width, soft.Height, PixelFormat.Rgb24);
        for (var y = 0; y < soft.Height; y++)
        {
            var from = soft.GetPixelSpan().Slice(y * soft.RowBytes, 4 * soft.Width);
            var to = image.Line(y);
            for (var x = 0; x < soft.Width; x++)
            {
                var shake = noise ? random.Next(-4, 5) : 0;
                for (var c = 0; c < 3; c++) to[3 * x + c] = (byte)Math.Clamp(from[4 * x + c] + shake, 0, 255);
            }
        }
        return image;
    }

    public void Dispose()
    {
        _canvas.Dispose();
        _bitmap.Dispose();
    }

    private PagePoint At(float x, float y)
    {
        var angle = Math.Atan(_lean);
        return new((float)((x * Math.Cos(angle) - y * Math.Sin(angle)) / _bitmap.Width), (float)((x * Math.Sin(angle) + y * Math.Cos(angle)) / _bitmap.Height));
    }
}
