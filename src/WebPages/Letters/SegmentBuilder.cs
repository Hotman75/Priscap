namespace PrinterApp.WebPages.Letters;

/// <summary>Cuts the lines that were read where a column or a zone ends, and joins the pieces of a same line.</summary>
internal static class SegmentBuilder
{
    /// <summary>In heights of the line: a wider gap is one between columns.</summary>
    private const double ColumnGap = 1.5, CellGap = 0.7;

    /// <param name="words">In reading order.</param>
    public static List<Segment> Build(IReadOnlyList<SeenWord> words)
    {
        List<List<SeenWord>> pieces = [];
        foreach (var line in Lines(words))
        {
            List<SeenWord> piece = [];
            foreach (var word in WordFilter.Join(line))
            {
                if (piece.Count > 0 && IsCut(piece[^1], word))
                {
                    pieces.Add(piece);
                    piece = [];
                }
                piece.Add(word);
            }
            if (piece.Count > 0) pieces.Add(piece);
        }
        return [.. JustifiedLines.Join(Join(AttachDots(pieces))).Select(p => new Segment(p))];
    }

    private static IEnumerable<List<SeenWord>> Lines(IReadOnlyList<SeenWord> words)
    {
        List<SeenWord> line = [];
        foreach (var word in words)
        {
            if (line.Count > 0 && Math.Abs(line[^1].Box.MiddleY - word.Box.MiddleY) > 0.5 * Math.Max(line[^1].Height, word.Height))
            {
                yield return line;
                line = [];
            }
            line.Add(word);
        }
        if (line.Count > 0) yield return line;
    }

    private static bool IsCut(SeenWord last, SeenWord word)
    {
        var gap = WordFilter.Gap(last, word);
        // A cell that goes over two columns has no line in the middle of its words.
        return gap > ColumnGap || !Equals(last.Zone, word.Zone) && (gap > CellGap || !IsSameGrid(last.Zone, word.Zone));
    }

    private static bool IsSameGrid(object? a, object? b) => a is CellZone c && b is CellZone d && ReferenceEquals(c.Grid, d.Grid);

    /// <summary>The dots of a list are sometimes read apart, as if they were a column.</summary>
    private static List<List<SeenWord>> AttachDots(List<List<SeenWord>> pieces)
    {
        foreach (var dot in pieces.Where(p => p.Count == 1).ToArray())
        {
            var item = pieces.Find(p => p != dot && p[0].Box.X > dot[0].Box.X && WordFilter.IsDotOf(dot[0], p[0])
                && Math.Abs(p[0].Box.MiddleY - dot[0].Box.MiddleY) < 0.5 * p[0].Height);
            if (item is null) continue;
            item[0] = item[0] with { Dot = item[0].Dot ?? dot[0].Box.X, Sign = dot[0].Text };
            pieces.Remove(dot);
        }
        return pieces;
    }

    /// <summary>Reading may stop in the middle of a line, and take the rest for another one.</summary>
    private static List<List<SeenWord>> Join(List<List<SeenWord>> pieces)
    {
        List<(List<SeenWord> Words, Box Box)> joined = [];
        foreach (var piece in pieces.Select(p => (Words: p, Box: Box.Around(p.Select(w => w.Box)))).OrderBy(p => p.Box.X))
        {
            var before = joined.FindIndex(j => Equals(j.Words[^1].Zone, piece.Words[0].Zone) && Math.Abs(j.Box.MiddleY - piece.Box.MiddleY) < 5
                && piece.Box.X - j.Box.Right > -2 && piece.Box.X - j.Box.Right < 0.8 * Math.Max(9, Math.Max(piece.Box.Height, j.Box.Height)));
            if (before < 0) joined.Add(piece);
            else joined[before] = ([.. joined[before].Words, .. piece.Words], Box.Around([joined[before].Box, piece.Box]));
        }
        return [.. joined.Select(j => j.Words)];
    }
}

/// <summary>A cell of a table drawn with lines.</summary>
internal sealed record CellZone(object Grid, int Row, int Column);
