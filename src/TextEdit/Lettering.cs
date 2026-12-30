using SkiaSharp;

namespace PrinterApp.TextEdit;

/// <summary>A font at a size, ready to write.</summary>
internal sealed class Lettering : IDisposable
{
    private readonly SKFont _font;

    /// <param name="size">In pixels.</param>
    public Lettering(SKTypeface typeface, double size) => _font = new(typeface, (float)size)
    {
        // On paper, letters are where the font says, not on whole pixels.
        Subpixel = true, LinearMetrics = true, Hinting = SKFontHinting.None, Edging = SKFontEdging.Antialias,
    };

    public bool Has(string text) => _font.ContainsGlyphs(text);

    /// <summary>How far the next letter starts, and the box of the ink from the start of the text on its baseline.</summary>
    public (double Advance, SKRect Ink) Measure(string text)
    {
        var advance = _font.MeasureText(text, out var ink);
        return (advance, ink);
    }

    /// <param name="x">Where the text starts.</param>
    public Mask Draw(string text, int width, int height, double x, double baseline)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Gray8, SKAlphaType.Opaque));
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = SKColors.White, IsAntialias = true })
        {
            canvas.Clear(SKColors.Black);
            canvas.DrawText(text, (float)x, (float)baseline, SKTextAlign.Left, _font, paint);
        }
        var mask = new Mask(width, height);
        for (var y = 0; y < height; y++)
        {
            var line = bitmap.GetPixelSpan().Slice(y * bitmap.RowBytes, width);
            var row = mask.Row(y);
            for (var i = 0; i < width; i++) row[i] = line[i] / 255f;
        }
        return mask;
    }

    public void Dispose() => _font.Dispose();
}
