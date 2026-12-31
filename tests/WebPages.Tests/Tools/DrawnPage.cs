using PrinterApp.Documents;
using SkiaSharp;

namespace PrinterApp.WebPages.Tests.Tools;

/// <summary>A page drawn with real letters, and the words that text recognition would find on it. All is in CSS pixels.</summary>
/// <param name="height">Half a sheet by default: a whole one takes twice as long to look at.</param>
/// <param name="lean">How much its lines go down, in pixels per pixel to the right.</param>
internal sealed class DrawnPage(double width = 794, double height = 560, double lean = 0)
{
    public const string Font = "Arial";

    public static readonly SKColor Ink = new(30, 30, 30), Line = new(90, 90, 90), Green = new(20, 90, 60);

    private readonly List<Action<SKCanvas>> _strokes = [];
    private readonly List<PageWord> _words = [];
    private readonly SKMatrix _turn = SKMatrix.CreateRotation((float)Math.Atan(lean), (float)width / 2, (float)height / 2);

    public SKColor Paper { get; init; } = new(244, 244, 244);

    /// <summary>What a poor scan does to the letters.</summary>
    public double Blur { get; init; }

    public double Width => width;

    public double Height => height;

    public IReadOnlyList<PageWord> Words => _words;

    /// <param name="foot">Where the letters stand.</param>
    /// <param name="read">What is read instead of the text. Empty when nothing is.</param>
    public DrawnPage Write(string text, double left, double foot, double size = 14, bool isBold = false, SKColor? color = null, string? read = null, bool isItalic = false)
    {
        using var font = MakeFont(size, isBold, isItalic);
        var words = text.Split(' ');
        var readWords = read?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? words;
        for (var i = 0; i < words.Length; i++)
        {
            if (i < readWords.Length) Read(readWords[i], left, foot, words[i], font);
            left += font.MeasureText(words[i] + " ");
        }
        var start = left - font.MeasureText(text + " ");
        _strokes.Add(c => Draw(c, text, start, foot, size, isBold, color ?? Ink, isItalic));
        return this;
    }

    public DrawnPage WriteTo(double right, string text, double foot, double size = 14, bool isBold = false) => Write(text, right - Measure(text, size, isBold), foot, size, isBold);

    public DrawnPage WriteAround(double middle, string text, double foot, double size = 14, bool isBold = false, SKColor? color = null) =>
        Write(text, middle - Measure(text, size, isBold) / 2, foot, size, isBold, color);

    /// <summary>The soft shadow of a text, a little under it.</summary>
    public DrawnPage Shade(string text, double left, double foot, double size)
    {
        _strokes.Add(c =>
        {
            using var font = MakeFont(size, true);
            using var soft = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 4);
            using var paint = new SKPaint { Color = SKColors.Black, MaskFilter = soft, IsAntialias = true };
            c.DrawText(text, (float)left, (float)foot + 2, SKTextAlign.Left, font, paint);
        });
        return this;
    }

    /// <summary>A line whose spaces are made wider, to end at the right edge.</summary>
    public DrawnPage WriteJustified(string text, double left, double right, double foot, double size = 14)
    {
        var words = text.Split(' ');
        var space = (right - left - words.Sum(w => Measure(w, size))) / (words.Length - 1);
        foreach (var word in words)
        {
            Write(word, left, foot, size);
            left += Measure(word, size) + space;
        }
        return this;
    }

    /// <summary>From right to left, each word and its letters.</summary>
    public DrawnPage WriteFromRight(string text, double right, double foot, double size = 14)
    {
        using var font = MakeFont(size, false);
        foreach (var word in text.Split(' '))
        {
            var seen = new string([.. word.Reverse()]);
            right -= font.MeasureText(seen);
            var left = right;
            Read(word, left, foot, seen, font);
            _strokes.Add(c => Draw(c, seen, left, foot, size, false, Ink, false));
            right -= font.MeasureText(" ");
        }
        return this;
    }

    public DrawnPage Fill(double x, double y, double wide, double high, SKColor color, double radius = 0) => Paint(x, y, wide, high, radius, () => new() { Color = color, IsAntialias = true });

    public DrawnPage Fade(double x, double y, double wide, double high, SKColor top, SKColor bottom) => Paint(x, y, wide, high, 0,
        () => new() { Shader = SKShader.CreateLinearGradient(new(0, (float)y), new(0, (float)(y + high)), [top, bottom], SKShaderTileMode.Clamp) });

    public DrawnPage Frame(double x, double y, double wide, double high, double radius = 0, double thickness = 1.3) =>
        Paint(x, y, wide, high, radius, () => new() { Color = Line, IsStroke = true, StrokeWidth = (float)thickness, IsAntialias = true });

    public DrawnPage Dot(double x, double y, double radius = 2.4, SKColor? color = null)
    {
        _strokes.Add(c =>
        {
            using var paint = new SKPaint { Color = color ?? Ink, IsAntialias = true };
            c.DrawCircle((float)x, (float)y, (float)radius, paint);
        });
        return this;
    }

    /// <summary>A signature: one line that goes up and down, and crosses itself. Nothing reads it.</summary>
    /// <param name="y">Of its middle.</param>
    public DrawnPage Sign(double x, double y, double wide, double high)
    {
        for (var t = 0.0; t < 1; t += 0.4 / (wide + 8 * high)) Dot(x + wide * (t + 0.06 * Math.Sin(t * 50)), y + high / 2 * Math.Sin(t * 25), 0.9);
        return this;
    }

    /// <summary>A line of dots.</summary>
    public DrawnPage Dots(double left, double right, double y, SKColor? color = null)
    {
        for (var x = left; x < right; x += 4) Dot(x, y, 0.9, color);
        return this;
    }

    /// <summary>A frame made of dashes.</summary>
    public DrawnPage Dashes(double x, double y, double wide, double high)
    {
        for (var i = x; i + 6 <= x + wide; i += 10) Fill(i, y, 6, 1.4, Line).Fill(i, y + high, 6, 1.4, Line);
        for (var j = y; j + 6 <= y + high; j += 10) Fill(x, j, 1.4, 6, Line).Fill(x + wide, j, 1.4, 6, Line);
        return this;
    }

    /// <summary>Hills and a sky: nothing in it is plain, nor even.</summary>
    public DrawnPage Photo(double x, double y, double wide, double high)
    {
        _strokes.Add(c =>
        {
            for (var i = 0; i < wide; i += 4)
            {
                for (var j = 0; j < high; j += 4)
                {
                    var wave = Math.Sin(i / 17.0) * 60 + Math.Cos(j / 13.0) * 60;
                    using var paint = new SKPaint { Color = new((byte)(125 + wave), (byte)(120 + Math.Sin((i + j) / 23.0) * 90), (byte)(110 - wave / 2)) };
                    c.DrawRect((float)(x + i), (float)(y + j), 4.2f, 4.2f, paint);
                }
            }
        });
        return this;
    }

    /// <summary>A table drawn with lines.</summary>
    public DrawnPage Lines(double[] columns, double[] rows)
    {
        foreach (var y in rows) Fill(columns[0], y, columns[^1] - columns[0] + 1, 1.2, Line);
        foreach (var x in columns) Fill(x, rows[0], 1.2, rows[^1] - rows[0] + 1, Line);
        return this;
    }

    public void Draw(SKCanvas canvas)
    {
        using var blurred = new SKPaint { ImageFilter = Blur > 0 ? SKImageFilter.CreateBlur((float)Blur, (float)Blur) : null };
        canvas.Concat(_turn);
        canvas.SaveLayer(blurred);
        foreach (var stroke in _strokes) stroke(canvas);
        canvas.Restore();
    }

    public static double Measure(string text, double size = 14, bool isBold = false)
    {
        using var font = MakeFont(size, isBold);
        return font.MeasureText(text);
    }

    private static SKFont MakeFont(double size, bool isBold, bool isItalic = false) => new(SKTypeface.FromFamilyName(
        Font, isBold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, isItalic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright), (float)size);

    private static void Draw(SKCanvas canvas, string text, double left, double foot, double size, bool isBold, SKColor color, bool isItalic)
    {
        using var font = MakeFont(size, isBold, isItalic);
        using var paint = new SKPaint { Color = color, IsAntialias = true };
        canvas.DrawText(text, (float)left, (float)foot, SKTextAlign.Left, font, paint);
    }

    private DrawnPage Paint(double x, double y, double wide, double high, double radius, Func<SKPaint> make)
    {
        _strokes.Add(c =>
        {
            using var paint = make();
            c.DrawRoundRect(SKRect.Create((float)x, (float)y, (float)wide, (float)high), (float)radius, (float)radius, paint);
        });
        return this;
    }

    private void Read(string word, double left, double foot, string seen, SKFont font)
    {
        font.MeasureText(seen, out var box);
        var (x, end, top, bottom) = ((float)left + box.Left, (float)left + box.Right, (float)foot + box.Top, (float)foot + box.Bottom);
        _words.Add(new(word, At(x, bottom), At(end, bottom), At(x, top)));
    }

    private PagePoint At(float x, float y) => _turn.MapPoint(x, y) is var point ? new(point.X / width, point.Y / height) : default;
}
