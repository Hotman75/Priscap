using PrinterApp.Imaging;

namespace PrinterApp.TextEdit;

/// <summary>The line of a word, as it is on the page.</summary>
/// <param name="Ink">Of the whole strip.</param>
/// <param name="Color">Of the ink of the word.</param>
/// <param name="Words">The word to write again first, then its neighbors, the closest first.</param>
/// <param name="Rows">Those the line stands on, in the strip.</param>
/// <param name="Side">What stays in place when the line gets longer.</param>
/// <param name="Begin">Where the words that tell the side start.</param>
internal sealed record SeenLine(LineStrip Strip, Mask Ink, (float R, float G, float B) Color, IReadOnlyList<SeenWord> Words, (int Top, int Bottom) Rows, LineSide Side, double Begin)
{
    // Between the noise of the paper and the heart of a letter.
    private const float Faintest = 0.12f, Fullest = 0.86f;

    /// <summary>A word is never made lighter than this part of its darkest pixels.</summary>
    private const float LightestShare = 0.6f;

    public SeenWord Target => Words[0];

    public static SeenLine? Read(PixelImage page, IReadOnlyList<WordBox> words, WordBox target)
    {
        var lean = PageLean.Find(page, Around(page, words));
        var origin = (target.Left + target.Right) / 2;
        double Level(WordBox w) => w.Middle - lean * ((w.Left + w.Right) / 2 - origin);
        var line = words.Where(w => Math.Abs(Level(w) - target.Middle) < target.Height * 0.4 && w.Height < target.Height * 2.5).OrderBy(w => w.Left).ToList();
        var at = line.IndexOf(target);
        var (highest, lowest) = (line.Min(w => Level(w) - w.Height / 2), line.Max(w => Level(w) + w.Height / 2));
        var high = lowest - highest;
        var top = (int)(highest - 0.6 * high);
        var strip = new LineStrip(page, lean, origin, top, (int)(2.2 * high) + 1);
        var rows = (Top: Math.Max(0, (int)(highest - top)), Bottom: Math.Min(strip.Height, (int)(lowest - top) + 1));

        var distances = Distances(strip);
        if (FindColor(strip, distances, (int)target.Left, (int)target.Right + 1, rows) is not { } found) return null;
        var ink = new Mask(strip.Width, strip.Height);
        for (var y = 0; y < ink.Height; y++)
            for (var x = 0; x < ink.Width; x++) ink[x, y] = Math.Clamp((distances[x, y] / found.Distance - Faintest) / (Fullest - Faintest), 0, 1);

        rows = Widen(ink, rows, (int)line[0].Left, (int)line[^1].Right, (int)(0.4 * high));

        // The word first: without it, there is nothing to compare.
        if (See(at) is not { } seen) return null;
        var others = Enumerable.Range(0, line.Count).Where(i => i != at && line[i].Text.Length > 2).OrderBy(i => Math.Abs(i - at)).Take(12).Select(See).OfType<SeenWord>();
        var (side, begin) = LineAlignment.Find(words, target, lean);
        return new(strip, ink, AsDark(found.Color, strip, distances, ink, seen.Box), [seen, .. others], rows, side, begin);

        SeenWord? See(int i)
        {
            var word = line[i];
            var reach = Math.Max(4, (int)(0.2 * high));
            var left = Math.Max((int)word.Left - reach, i > 0 ? (int)line[i - 1].Right + 2 : 0);
            var right = Math.Min((int)word.Right + reach, i < line.Count - 1 ? (int)line[i + 1].Left - 2 : strip.Width);
            return SeenWord.Find(word.Text, ink, (left, right), ((int)word.Left, (int)word.Right + 1), rows);
        }
    }

    /// <summary>The foot of a letter, or its accent, may have been left out of the box: goes on to the first empty row.</summary>
    private static (int Top, int Bottom) Widen(Mask ink, (int Top, int Bottom) rows, int left, int right, int most)
    {
        var (top, bottom) = rows;
        while (top > 0 && rows.Top - top < most && HasInk(top)) top--;
        while (bottom < ink.Height && bottom - rows.Bottom < most && HasInk(bottom - 1)) bottom++;
        // The soft edge of the ink.
        return (Math.Max(0, top - 2), Math.Min(ink.Height, bottom + 2));

        bool HasInk(int row)
        {
            for (var x = Math.Max(0, left); x < Math.Min(ink.Width, right); x++) if (ink[x, row] > 0.2f) return true;
            return false;
        }
    }

    private static PixelRectangle Around(PixelImage page, IReadOnlyList<WordBox> words)
    {
        var left = Math.Clamp((int)words.Min(w => w.Left), 0, page.Width - 1);
        var top = Math.Clamp((int)words.Min(w => w.Top), 0, page.Height - 1);
        return new(left, top,
            Math.Clamp((int)words.Max(w => w.Right) - left, 1, page.Width - left), Math.Clamp((int)words.Max(w => w.Bottom) - top, 1, page.Height - top));
    }

    /// <summary>How far each pixel is from the paper, whatever the color of either.</summary>
    private static Mask Distances(LineStrip strip)
    {
        var mask = new Mask(strip.Width, strip.Height);
        for (var y = 0; y < mask.Height; y++)
        {
            var row = mask.Row(y);
            for (var x = 0; x < row.Length; x++)
            {
                var (p, paper) = (strip.At(x, y), strip.PaperAt(x));
                var (r, g, b) = (p.R - paper.R, p.G - paper.G, p.B - paper.B);
                row[x] = MathF.Sqrt((r * r + g * g + b * b) / 3);
            }
        }
        return mask;
    }

    /// <summary>
    /// The darkest pixels of a wide stroke are the noise of the scanner: the whole word is lighter. Brings the color back to
    /// what makes a word of the same ink as dark as this one.
    /// </summary>
    private static (float R, float G, float B) AsDark((float R, float G, float B) color, LineStrip strip, Mask distances, Mask ink, InkBox word)
    {
        var paper = strip.PaperAt((word.Left + word.Right) / 2);
        var (r, g, b) = (color.R - paper.R, color.G - paper.G, color.B - paper.B);
        var full = MathF.Sqrt((r * r + g * g + b * b) / 3);
        var (seen, inked) = (0f, 0f);
        for (var y = word.Top; y < word.Bottom; y++)
        {
            for (var x = word.Left; x < word.Right; x++)
            {
                if (ink.Or0(x, y) <= 0) continue;
                seen += distances[x, y];
                inked += ink[x, y];
            }
        }
        if (inked <= 0 || full <= 0) return color;
        var share = Math.Clamp(seen / (inked * full), LightestShare, 1);
        return (paper.R + r * share, paper.G + g * share, paper.B + b * share);
    }

    /// <summary>The color of the darkest pixels of the word: the others are partly paper.</summary>
    private static ((float R, float G, float B) Color, float Distance)? FindColor(LineStrip strip, Mask distances, int left, int right, (int Top, int Bottom) rows)
    {
        var pixels = new List<(float Distance, (float R, float G, float B) Color)>();
        for (var y = rows.Top; y < rows.Bottom; y++)
            for (var x = Math.Max(0, left); x < Math.Min(strip.Width, right); x++) pixels.Add((distances[x, y], strip.At(x, y)));
        // Below, it is a stain or the noise of the scanner.
        const float Visible = 24;
        var inked = pixels.Where(p => p.Distance > Visible).OrderByDescending(p => p.Distance).ToList();
        if (inked.Count < 8) return null;
        var heart = inked.Take(Math.Max(4, inked.Count * 15 / 100)).ToList();
        // The strokes of a small text are thin: few of its pixels hold nothing but ink.
        var full = inked.Take(Math.Max(4, inked.Count * 4 / 100)).ToList();
        return ((Middle(full, p => p.Color.R), Middle(full, p => p.Color.G), Middle(full, p => p.Color.B)), Middle(heart, p => p.Distance));

        static float Middle(List<(float Distance, (float R, float G, float B) Color)> of, Func<(float Distance, (float R, float G, float B) Color), float> pick) => of.Select(pick).Order().ElementAt(of.Count / 2);
    }
}
