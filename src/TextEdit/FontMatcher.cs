using SkiaSharp;

namespace PrinterApp.TextEdit;

/// <summary>Finds the font a line is written with, by writing its words again with each and comparing.</summary>
internal static class FontMatcher
{
    private const float Reference = 200;

    /// <param name="words">The first one is the word to write again.</param>
    /// <param name="text">What will be written: a font without its letters is of no use.</param>
    /// <returns>The closest first.</returns>
    public static IReadOnlyList<FontMatch> Rank(IReadOnlyList<SeenWord> words, string text, FontCatalog catalog, CancellationToken cancellation)
    {
        var matches = new List<FontMatch>();
        foreach (var (name, styles) in catalog.Families)
        {
            cancellation.ThrowIfCancellationRequested();
            var trials = styles.Select(s => Try(s, words, text)).OfType<Trial>().ToArray();
            if (trials.Length == 0) continue;
            // A line may mix styles, seldom families: the family is that of the whole line, the style that of the word alone.
            var error = Enumerable.Range(0, words.Count).Average(w => trials.Min(t => t.Errors[w]));
            var best = trials.MinBy(t => t.Errors[0])!;
            matches.Add(new(name, best.Typeface, best.Size, error));
        }
        if (matches.Count == 0) return [];
        // Some fonts borrow the letters of a better known one, which comes first in the catalog.
        var least = matches.Min(m => m.Error);
        var first = matches.First(m => m.Error <= least * 1.02 + 0.002);
        return [first, .. matches.Where(m => m != first).OrderBy(m => m.Error)];
    }

    private static Trial? Try(SKTypeface typeface, IReadOnlyList<SeenWord> words, string text)
    {
        using var reference = new Lettering(typeface, Reference);
        if (!reference.Has(text) || words.Any(w => !reference.Has(w.Text))) return null;
        var boxes = words.Select(w => reference.Measure(w.Text).Ink).ToArray();
        if (boxes.Any(b => b.Width <= 0 || b.Height <= 0)) return null;
        var sizes = words.Select((w, i) => (
            High: Reference * w.Box.Height / boxes[i].Height, Wide: Reference * w.Box.Width / boxes[i].Width)).ToArray();
        var size = Median([.. sizes.SelectMany(s => new[] { s.High, s.Wide })]);
        var own = (sizes[0].High + sizes[0].Wide) / 2;
        // Larger or smaller than its neighbors on purpose.
        if (Math.Abs(own / size - 1) > 0.12) size = own;
        if (size is < 4 or > 2000) return null;
        using var letters = new Lettering(typeface, size);
        return new(typeface, size, [.. words.Select(w => Compare(letters, w))]);
    }

    private static double Compare(Lettering letters, SeenWord word)
    {
        var ink = letters.Measure(word.Text).Ink;
        var (width, height) = (word.Ink.Width, word.Ink.Height);
        // Laid center on center: the size is what is judged, not the place.
        var drawn = letters.Draw(word.Text, width, height, width / 2.0 - ink.MidX, height / 2.0 - ink.MidY).Soften(1.1);
        double apart = 0, total = 0;
        for (var y = 0; y < height; y++)
        {
            var a = drawn.Row(y);
            var b = word.Ink.Row(y);
            for (var x = 0; x < width; x++) (apart, total) = (apart + Math.Abs(a[x] - b[x]), total + b[x]);
        }
        return apart / Math.Max(1, total);
    }

    internal static double Median(double[] values)
    {
        Array.Sort(values);
        return (values[(values.Length - 1) / 2] + values[values.Length / 2]) / 2;
    }

    private sealed record Trial(SKTypeface Typeface, double Size, double[] Errors);
}

/// <param name="Size">In pixels of the page.</param>
/// <param name="Error">0 when nothing differs.</param>
internal sealed record FontMatch(string Family, SKTypeface Typeface, double Size, double Error);
