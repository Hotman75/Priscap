using PrinterApp.WebPages.Letters;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Shapes;

namespace PrinterApp.WebPages.Plan;

/// <summary>
/// Finds the tables without lines around their cells: rows close to each other, cut at the same places, with few words in each cell.
/// Some of their rows may be colored, or have a line under them.
/// </summary>
internal static class OpenTableFinder
{
    private const int LeastRows = 3, MostWords = 4;

    /// <summary>In sizes of the letters, from a row to the next one.</summary>
    private const double Farthest = 2.8, FarthestColored = 4;

    /// <summary>In CSS pixels, for a row over a color.</summary>
    private const double HighestRow = 64, NarrowestRow = 150;

    /// <param name="segments">What is put in a table is taken away from them.</param>
    /// <param name="shapes">Those that draw its rows are taken away.</param>
    public static List<Table> Find(List<Segment> segments, List<Shape> shapes)
    {
        Fill[] bands = [.. shapes.OfType<Fill>().Where(f => IsBand(f, segments))];
        var others = shapes.Where(s => s is not (Rule or Photo { IsUnread: true }) && !bands.Contains(s)).ToArray();
        List<Table> tables = [];
        List<Segment[]> rows = [];
        foreach (var line in Lines(segments.Where(s => !others.Any(o => o.Box.HoldsMiddleOf(s.Box)))))
        {
            if (rows.Count > 0 && Follows(rows[^1], line))
            {
                rows.Add(line);
                continue;
            }
            Close();
            rows = [line];
        }
        Close();
        return tables;

        bool Follows(Segment[] row, Segment[] next)
        {
            var isColored = bands.Any(b => b.Box.HoldsMiddleOf(row[0].Box) || b.Box.HoldsMiddleOf(next[0].Box));
            return IsAligned(row, next) && next[0].Box.MiddleY - row[0].Box.MiddleY < (isColored ? FarthestColored : Farthest) * next[0].Look.Size;
        }

        void Close()
        {
            if (rows.Count < LeastRows || Figures.Median(rows.SelectMany(r => r).Select(s => (double)s.Words.Count)) > MostWords) return;
            tables.Add(OpenTable.Describe(rows, bands, shapes));
            foreach (var segment in rows.SelectMany(r => r)) segments.Remove(segment);
        }
    }

    /// <summary>A color behind several texts of one line.</summary>
    private static bool IsBand(Fill fill, List<Segment> segments)
    {
        if (fill.Children.Count > 0 || fill.Box.Height > HighestRow || fill.Box.Width < NarrowestRow) return false;
        var inside = segments.FindAll(s => fill.Box.HoldsMiddleOf(s.Box));
        return inside.Count > 1 && inside.Max(s => s.Box.MiddleY) - inside.Min(s => s.Box.MiddleY) < 5;
    }

    private static List<Segment[]> Lines(IEnumerable<Segment> segments)
    {
        List<List<Segment>> lines = [];
        foreach (var segment in segments.OrderBy(s => s.Box.MiddleY))
        {
            if (lines.Count > 0 && segment.Box.MiddleY - lines[^1][0].Box.MiddleY < 5) lines[^1].Add(segment);
            else lines.Add([segment]);
        }
        return [.. lines.Select(l => l.OrderBy(s => s.Box.X).ToArray())];
    }

    private static bool IsAligned(Segment[] row, Segment[] next) =>
        row.Length > 1 && row.Length == next.Length
        && row.Zip(next).All(p => Math.Abs(p.First.Box.X - p.Second.Box.X) < 5 || Math.Abs(p.First.Box.Right - p.Second.Box.Right) < 5);
}
