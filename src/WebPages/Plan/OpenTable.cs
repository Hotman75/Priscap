using PrinterApp.WebPages.Letters;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Shapes;

namespace PrinterApp.WebPages.Plan;

/// <summary>Makes a table from texts that stand in rows, and from the colors and the lines of these rows.</summary>
internal static class OpenTable
{
    /// <param name="rows">With the same number of cells.</param>
    /// <param name="bands">Among the shapes, the colors that may be those of a row.</param>
    /// <param name="shapes">Those of the table are taken away.</param>
    public static Table Describe(IReadOnlyList<Segment[]> rows, IReadOnlyList<Fill> bands, List<Shape> shapes)
    {
        var text = Box.Around(rows.SelectMany(r => r).Select(s => s.Box));
        double[] middles = [.. rows.Select(r => Figures.Median(r.Select(s => s.Box.MiddleY)))];
        var step = (middles[^1] - middles[0]) / (rows.Count - 1);

        var colors = middles.Select(m => bands.FirstOrDefault(b => b.Box.Y < m && b.Box.Bottom > m && b.Box.X < text.MiddleX && b.Box.Right > text.MiddleX)).ToArray();
        var lines = middles.Select(m => shapes.OfType<Rule>().FirstOrDefault(r => !r.IsUpright && !r.IsDotted
            && r.Box.MiddleY > m && r.Box.MiddleY < m + step && r.Box.Width > 0.9 * text.Width && r.Box.X < text.X + 8 && r.Box.Right > text.Right - 8)).ToArray();
        Box[] drawn = [.. colors.OfType<Fill>().Select(f => f.Box), .. lines.OfType<Rule>().Select(r => r.Box)];
        shapes.RemoveAll(s => colors.Contains(s) || lines.Contains(s));

        var around = Box.Around([text, .. drawn]);
        var margin = colors.Any(c => c is not null) ? Math.Max(0, Math.Round(text.X - around.X)) : 0;
        // Letters that go under the last line.
        var height = drawn.Length > 0 ? step : (text.Height + rows[0][0].Look.Size * 0.3) / rows.Count;
        var top = drawn.Length > 0 ? middles[0] - step / 2 : text.Y;

        var (sides, starts) = FindColumns(rows, around, margin);
        IReadOnlyList<Cell>[] cells = [.. rows.Select(r => r.Select((s, i) => new Cell(s.MarkedText, sides[i], s.Look, s.Color, margin > 0 ? margin : null) { Lines = [new(s.Box, [s.MarkedText])] }).ToArray())];
        // A color that comes back is not that of a heading.
        var isHeading = colors[0] is { } first && !colors.Skip(1).Any(c => c is not null && c.Color.Apart(first.Color) < 16);
        Shade? heading = isHeading ? colors[0]!.Color : GridReader.IsHeading(cells) ? colors[0]?.Color ?? new(255, 255, 255) : null;
        return new(new(around.X, top, around.Width, height * rows.Count), cells, starts, height, heading, null, [.. colors.Zip(lines, (c, l) => new Strip(c?.Color, l?.Line))]);
    }

    /// <returns>Where the text of each column leans, and where each of them starts, then where the last one ends.</returns>
    private static (Side[] Sides, double[] Starts) FindColumns(IReadOnlyList<Segment[]> rows, Box around, double margin)
    {
        Box[][] columns = [.. Enumerable.Range(0, rows[0].Length).Select(i => rows.Select(r => r[i].Box).ToArray())];
        Side[] sides = [.. columns.Select(c => Spread(c.Select(b => b.Right)) < Spread(c.Select(b => b.X)) ? Side.End : Side.Start)];
        List<double> starts = [around.X];
        for (var i = 1; i < columns.Length; i++)
        {
            var (end, next) = (columns[i - 1].Max(b => b.Right), columns[i].Min(b => b.X));
            starts.Add((sides[i - 1], sides[i]) switch
            {
                (_, Side.Start) => next - margin,
                (Side.End, _) => Math.Min(end + margin, next),
                _ => (end + next) / 2,
            });
        }
        return (sides, [.. starts, around.Right]);
    }

    private static double Spread(IEnumerable<double> values)
    {
        var all = values.ToArray();
        return all.Max() - all.Min();
    }
}
