using PrinterApp.WebPages.Letters;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Shapes;

namespace PrinterApp.WebPages.Plan;

/// <summary>Makes a table from the lines that draw it. An area of color over its first row makes a heading of it.</summary>
internal static class GridReader
{
    private static readonly Shade Paper = new(255, 255, 255);

    /// <param name="segments">What is put in a cell is taken away from them.</param>
    public static Table Read(Grid grid, List<Segment> segments, IReadOnlyList<Shape> shapes)
    {
        List<double> rows = [.. grid.Rows], columns = [.. grid.Columns];
        Shade? heading = null;
        foreach (var fill in shapes.OfType<Fill>().Where(f => Math.Abs(f.Box.Width - grid.Box.Width) < 14 && Math.Abs(f.Box.X - grid.Box.X) < 9))
        {
            var isAbove = Math.Abs(fill.Box.Bottom - rows[0]) < 5;
            if (!isAbove && Math.Abs(fill.Box.Y - rows[0]) >= 5) continue;
            heading = fill.Color;
            if (isAbove) rows.Insert(0, fill.Box.Y);
        }
        // The outer lines may be missing.
        if (columns.All(c => Math.Abs(c - grid.Box.X) > 8)) columns.Insert(0, grid.Box.X);
        if (columns.All(c => Math.Abs(c - grid.Box.Right) > 8)) columns.Add(grid.Box.Right);

        Photo[] photos = [.. shapes.OfType<Photo>().Where(p => grid.Box.Holds(p.Box, 4))];
        List<IReadOnlyList<Cell>> cells = [];
        foreach (var (top, bottom) in rows.Zip(rows.Skip(1)))
            cells.Add([.. columns.Zip(columns.Skip(1), (left, right) => ReadCell(Box.Between(left, top, right, bottom), segments, grid.Unread, photos))]);
        if (heading is null && IsHeading(cells)) heading = Paper;
        IEnumerable<Strip> strips = rows.Zip(rows.Skip(1), (top, bottom) => new Strip(FindColor(shapes, grid.Box, (top + bottom) / 2), null));
        return new(Box.Between(columns[0], rows[0], columns[^1], rows[^1]), cells, columns, Figures.Median(rows.Zip(rows.Skip(1), (a, b) => b - a)), heading, grid.Line, [.. strips]);
    }

    /// <returns>Null for the paper.</returns>
    private static Shade? FindColor(IReadOnlyList<Shape> shapes, Box table, double middle) =>
        shapes.OfType<Fill>().FirstOrDefault(f => f.Box.Y < middle && f.Box.Bottom > middle && f.Box.Width > 0.9 * table.Width && f.Box.X < table.MiddleX && f.Box.Right > table.MiddleX)?.Color;

    /// <summary>Whether the first row alone is in bold letters.</summary>
    public static bool IsHeading(IReadOnlyList<IReadOnlyList<Cell>> rows) => rows.Count > 1 && rows[0].All(c => c.IsBold) && !rows[1].All(c => c.IsBold);

    private static Cell ReadCell(Box place, List<Segment> segments, IReadOnlyList<Box> unread, Photo[] photos)
    {
        Picture[] shown = [.. photos.Where(p => place.HoldsMiddleOf(p.Box)).Select(p => new Picture(p.Box, p.IsUnread ? "" : TakeText(p.Box, segments), p.IsUnread))];
        Segment[] inside = [.. segments.Where(s => place.HoldsMiddleOf(s.Box))];
        Box[] pictures = [.. unread.Where(place.HoldsMiddleOf)];
        Box? picture = pictures.Length > 0 ? Box.Around(pictures) : null;
        if (inside.Length == 0) return new("", picture is { } alone ? FindSide(place, alone) : Side.Start, null, null, null, picture, shown);
        segments.RemoveAll(inside.Contains);
        var text = Box.Around(inside.Select(s => s.Box));
        var lines = CellLine.Of(place, inside);
        var first = inside.MinBy(s => (s.Box.MiddleY > lines[0].Box.Bottom, s.Box.X))!;
        return new(string.Join(' ', lines.Select(l => l.Text)), FindSide(place, text), first.Look, first.Color, text.X - place.X, picture, shown) { Lines = lines };
    }

    private static Side FindSide(Box cell, Box content)
    {
        var (before, after) = (content.X - cell.X, cell.Right - content.Right);
        return after < before - 6 && after < 24 ? Side.End : Math.Abs(before - after) < 4 && before > 16 ? Side.Center : Side.Start;
    }

    /// <summary>What was read in a photo stays in it.</summary>
    private static string TakeText(Box photo, List<Segment> segments)
    {
        var inside = segments.FindAll(s => photo.Holds(s.Box));
        segments.RemoveAll(inside.Contains);
        return string.Join(' ', inside.OrderBy(s => s.Box.Y).Select(s => s.MarkedText));
    }
}
