namespace PrinterApp.WebPages.Letters;

/// <summary>
/// Joins again the lines that were cut because their words are far apart: a text that fills its column has such lines.
/// The line above or under them, that has the same edges, tells them from cells or from columns.
/// </summary>
internal static class JustifiedLines
{
    /// <summary>In heights of the line.</summary>
    private const double WidestGap = 7, FarthestLine = 2.4, DeepestIndent = 3;

    /// <summary>In CSS pixels, between the edges of two lines.</summary>
    private const double SameEdge = 4;

    /// <summary>How small the usual gap of a line may be, compared with its largest: they were made wider together.</summary>
    private const double EvenGaps = 0.4;

    public static List<List<SeenWord>> Join(List<List<SeenWord>> pieces)
    {
        var all = pieces.ConvertAll(p => new Piece(p));
        // A line that was joined shows the edges of the column to the next one.
        while (Find(all) is { } run)
        {
            var first = all.IndexOf(run[0]);
            all[first] = new([.. run.SelectMany(p => p.Words)]);
            all.RemoveAll(p => run.Contains(p));
        }
        return all.ConvertAll(p => p.Words);
    }

    /// <returns>The pieces of a line, from the left. Null when no line is left to join.</returns>
    private static List<Piece>? Find(List<Piece> all)
    {
        foreach (var first in all)
        {
            List<Piece> run = [first];
            foreach (var next in all.Where(p => p != first && IsAfter(first, p)).OrderBy(p => p.Box.X))
            {
                if (next.Box.X - run[^1].Box.Right > WidestGap * first.Height) break;
                run.Add(next);
                var line = new Piece([.. run.SelectMany(p => p.Words)]);
                if (AreEven(line.Words) && all.Any(p => !run.Contains(p) && HasSameEdges(line, p))) return run;
            }
        }
        return null;
    }

    private static bool IsAfter(Piece piece, Piece next) =>
        Equals(piece.Words[^1].Zone, next.Words[0].Zone) && next.Box.X > piece.Box.Right && Math.Abs(next.Box.MiddleY - piece.Box.MiddleY) < 0.4 * piece.Height;

    /// <param name="other">A line above or under, all of it in one piece.</param>
    private static bool HasSameEdges(Piece line, Piece other)
    {
        var step = Math.Abs(other.Box.MiddleY - line.Box.MiddleY) / line.Height;
        var indent = line.Box.X - other.Box.X;
        return step is > 0.6 and < FarthestLine && Equals(line.Words[0].Zone, other.Words[0].Zone) && other.Words.Count > 2
            && Math.Abs(line.Box.Right - other.Box.Right) < SameEdge
            && (Math.Abs(indent) < SameEdge || indent > 0 && indent < DeepestIndent * line.Height && other.Box.MiddleY > line.Box.MiddleY);
    }

    private static bool AreEven(List<SeenWord> words)
    {
        double[] gaps = [.. words.Zip(words.Skip(1), (a, b) => b.Box.X - a.Box.Right).Order()];
        return gaps[(gaps.Length - 1) / 2] >= EvenGaps * gaps[^1];
    }

    private sealed class Piece(List<SeenWord> words)
    {
        public List<SeenWord> Words => words;

        public Box Box { get; } = Box.Around(words.Select(w => w.Box));

        public double Height { get; } = Pixels.Figures.Median(words.Select(w => w.Height));
    }
}
