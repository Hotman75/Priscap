using PrinterApp.Imaging;

namespace PrinterApp.TextEdit;

/// <summary>How much the lines of a page go down, in pixels per pixel to the right: a sheet is never laid quite straight.</summary>
internal static class PageLean
{
    private const double Steepest = 0.04;

    /// <summary>Lines are straight when their rows are either full or empty: the sum of the squares is then the highest.</summary>
    /// <param name="box">The part of the page that has text.</param>
    public static double Find(PixelImage page, PixelRectangle box)
    {
        var step = Math.Max(1, box.Width / 1200);
        var points = new List<(int X, int Y, int Ink)>();
        for (var y = box.Y; y < box.Y + box.Height; y++)
        {
            var line = page.Line(y);
            var size = page.Format == PixelFormat.Rgb24 ? 3 : 1;
            for (var x = box.X; x < box.X + box.Width; x += step)
            {
                // Paper seen as ink adds the same to each row, and a shadow little: only the edges of the letters matter.
                var level = line[x * size + size / 2];
                if (level < 128) points.Add((x - box.X, y - box.Y, 1));
            }
        }
        if (points.Count < 200) return 0;
        // A few lines are enough, and a page full of a dark picture would take long.
        var each = points.Count / 60_000 + 1;
        var kept = points.Where((_, i) => i % each == 0).ToArray();
        var rows = new int[box.Height + (int)(2 * Steepest * box.Width) + 3];
        var coarse = Best(0, Steepest, 0.002);
        var fine = Best(coarse, 0.002, 0.00025);
        // Too little to be seen, or to be sure of.
        return Score(fine) > Score(0) * 1.02 ? fine : 0;

        double Best(double middle, double reach, double by)
        {
            var (best, highest) = (middle, Score(middle));
            for (var lean = middle - reach; lean <= middle + reach + by / 2; lean += by)
                if (Score(lean) is var score && score > highest) (best, highest) = (lean, score);
            return best;
        }

        double Score(double lean)
        {
            Array.Clear(rows);
            var shift = Steepest * box.Width + 1;
            foreach (var (x, y, ink) in kept) rows[Math.Clamp((int)(y - lean * x + shift), 0, rows.Length - 1)] += ink;
            return rows.Sum(r => (double)r * r);
        }
    }
}
