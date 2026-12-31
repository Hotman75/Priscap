using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Shapes;

/// <summary>
/// Finds the printed screens among the tables and the lines: their dots join into lines that are close to each other all over an area.
/// Nobody writes in there: they are pictures.
/// </summary>
internal static class FinePattern
{
    /// <summary>In CSS pixels, from a line to the next one. A text needs more.</summary>
    private const double Closest = 12;

    private const int LeastLines = 20, LeastCells = 400;

    /// <summary>In CSS pixels, for lines that start and end at the same places.</summary>
    private const double Even = 6;

    /// <returns>The same shapes, a picture standing for those that only draw a pattern.</returns>
    public static IReadOnlyList<Shape> ToPhotos(IReadOnlyList<Shape> shapes, IReadOnlyList<SheetWord> words)
    {
        Box[] patterns = [.. shapes.OfType<Grid>().Where(IsFine).Select(g => g.Box), .. Groups([.. shapes.OfType<Rule>().Where(r => !r.IsUpright)])];
        patterns = [.. patterns.Where(p => !words.Any(w => p.HoldsMiddleOf(w.Box)))];
        return patterns.Length == 0 ? shapes : [.. shapes.Where(s => !patterns.Any(p => p.Holds(s.Box))), .. patterns.Select(p => new Photo(p))];
    }

    private static bool IsFine(Grid grid) =>
        (grid.Rows.Count - 1) * (grid.Columns.Count - 1) >= LeastCells && Step(grid.Rows) < Closest && Step(grid.Columns) < Closest;

    private static double Step(IReadOnlyList<double> lines) => Figures.Median(lines.Zip(lines.Skip(1), (a, b) => b - a));

    private static IEnumerable<Box> Groups(IReadOnlyList<Rule> rules)
    {
        List<List<Box>> groups = [];
        foreach (var line in rules.Select(r => r.Box).OrderBy(b => b.Y))
        {
            var group = groups.Find(g => line.Y - g[^1].Y < Closest && Math.Abs(line.X - g[^1].X) < Even && Math.Abs(line.Right - g[^1].Right) < Even);
            if (group is null) groups.Add([line]);
            else group.Add(line);
        }
        return groups.Where(g => g.Count >= LeastLines).Select(Box.Around);
    }
}
