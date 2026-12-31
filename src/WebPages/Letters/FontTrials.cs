using System.Collections.Concurrent;
using PrinterApp.Export.Texts;
using PrinterApp.TextEdit;
using PrinterApp.WebPages.Pixels;
using SkiaSharp;

namespace PrinterApp.WebPages.Letters;

/// <summary>How much a text looks like a font.</summary>
/// <param name="Likeness">The higher, the closer.</param>
/// <param name="Size">In CSS pixels.</param>
internal sealed record FontTrial(WebFont Font, bool IsBold, bool IsItalic, double Likeness, double Size);

/// <summary>Writes words again with each font, and compares them with those of the page.</summary>
/// <param name="blur">Of the page, in CSS pixels: how far a scan spreads the edge of a letter. It makes small letters look bold.</param>
/// <param name="isKept">Whether the letters written again serve for other words: those of an amount seldom do.</param>
internal sealed class FontTrials(IReadOnlyList<WebFont> fonts, double blur, bool isKept = true)
{
    /// <summary>In pixels, for the letters written again.</summary>
    private const double Reference = 64;

    /// <summary>The longest words of a line tell enough.</summary>
    private const int EnoughWords = 4;

    private readonly ConcurrentDictionary<(string Text, SKTypeface Typeface, int Blur), Model?> _models = [];

    /// <returns>In the order of the fonts. Empty when none of them has these letters.</returns>
    public IReadOnlyList<FontTrial> Of(IReadOnlyList<SeenWord> words)
    {
        var longest = words.OrderByDescending(w => w.Drawn.Length).Take(EnoughWords).ToArray();
        List<FontTrial> trials = [];
        foreach (var font in fonts)
            foreach (var isItalic in new[] { false, true })
                foreach (var isBold in new[] { false, true })
                    if (font.Find(isBold, isItalic) is { } typeface && Try(longest, typeface) is var (likeness, size)) trials.Add(new(font, isBold, isItalic, likeness, size));
        return trials;
    }

    /// <summary>With one font only.</summary>
    /// <param name="look">Tells which one.</param>
    public double Likeness(SeenWord word, FontTrial look) =>
        look.Font.Find(look.IsBold, look.IsItalic) is { } typeface && Try([word], typeface) is var (likeness, _) ? likeness : double.NegativeInfinity;

    /// <summary>The size that gives these words their width with one font only, in CSS pixels. A blur hardly changes it.</summary>
    /// <returns>Null when the font does not have these letters.</returns>
    public double? SizeOf(IReadOnlyList<SeenWord> words, FontTrial look)
    {
        if (look.Font.Find(look.IsBold, look.IsItalic) is not { } typeface) return null;
        var (wide, forOne) = (0.0, 0.0);
        foreach (var word in words)
        {
            if (Try([word], typeface) is not var (_, size) || size <= 0) return null;
            wide += word.Ink.Box.Width;
            forOne += word.Ink.Box.Width / size;
        }
        return forOne > 0 ? wide / forOne : null;
    }

    private (double Likeness, double Size)? Try(SeenWord[] words, SKTypeface typeface)
    {
        var compared = new (double Likeness, double Size)[words.Length];
        for (var i = 0; i < words.Length; i++)
        {
            var size = Math.Max(1, LetterSize.Of(words[i].Drawn, words[i].Ink.Box.Height).Size);
            var key = (words[i].Drawn, typeface, (int)Math.Round(blur * Reference / size));
            if ((isKept ? _models.GetOrAdd(key, Draw) : Draw(key)) is not { } model) return null;
            compared[i] = Compare(words[i].Ink, model);
        }
        return (compared.Average(c => c.Likeness), Figures.Median(compared.Select(c => c.Size)));
    }

    private static (double Likeness, double Size) Compare(WordInk ink, Model model)
    {
        var (wide, high) = (ink.Box.Width / model.Width, ink.Box.Height / model.Height);
        // A font with other proportions, or with thicker strokes, is another font.
        var likeness = ink.Drawing.Likeness(model.Drawing) - 1.2 * Math.Abs(Math.Log(wide / high)) - 0.5 * Math.Abs(ink.Drawing.Density - model.Drawing.Density);
        return (likeness, wide);
    }

    private static Model? Draw((string Text, SKTypeface Typeface, int Blur) key)
    {
        using var letters = new Lettering(key.Typeface, Reference);
        if (!letters.Has(key.Text)) return null;
        var ink = letters.Measure(key.Text).Ink;
        var (width, height) = ((int)Math.Ceiling(ink.Width), (int)Math.Ceiling(ink.Height));
        if (width is <= 0 or > 20_000 || height <= 0) return null;
        var mask = letters.Draw(key.Text, width, height, -ink.Left, -ink.Top);
        var drawing = new float[width * height];
        for (var y = 0; y < height; y++) mask.Row(y).CopyTo(drawing.AsSpan(y * width));
        if (key.Blur > 0) Blur.Apply(drawing, width, height, key.Blur);
        return new(ink.Width / Reference, ink.Height / Reference, new(drawing, width, height));
    }

    /// <param name="Width">For letters of one pixel.</param>
    /// <param name="Height">For letters of one pixel.</param>
    private sealed record Model(double Width, double Height, Thumbnail Drawing);
}
