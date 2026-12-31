namespace PrinterApp.WebPages.Plan;

/// <summary>Cuts a zone into bands from the top to the bottom, then each band into columns, and so on.</summary>
internal static class LayoutCutter
{
    /// <summary>In CSS pixels. Two lines may overlap a little, two columns never touch.</summary>
    private const double BetweenBands = -3, BetweenColumns = 4;

    /// <param name="blocks">At least one.</param>
    public static Block Cut(IReadOnlyList<Block> blocks)
    {
        if (blocks.Count == 1) return blocks[0];
        var box = Box.Around(blocks.Select(b => b.Box));
        var bands = Split(blocks, b => (b.Y, b.Bottom), BetweenBands);
        if (bands.Count > 1)
        {
            if (SideBySide.Find(bands) is not var (first, count, sides)) return new Pile(box, [.. bands.Select(Cut)]);
            var row = InRow(Box.Around(sides.SelectMany(s => s).Select(b => b.Box)), sides);
            return count == bands.Count ? row : new Pile(box, [.. bands.Take(first).Select(Cut), row, .. bands.Skip(first + count).Select(Cut)]);
        }
        var columns = Split(blocks, b => (b.X, b.Right), BetweenColumns);
        return columns.Count > 1 ? InRow(box, columns) : new Pile(box, [.. blocks.OrderBy(b => b.Box.Y)]);
    }

    /// <summary>A text and the upright line before it are one block: they make no row.</summary>
    private static Block InRow(Box box, List<List<Block>> columns)
    {
        var row = JoinLines(columns);
        return row.Count == 1 ? row[0] : new Row(box, row);
    }

    /// <summary>An upright line is drawn at the start of the column that comes after it.</summary>
    private static List<Block> JoinLines(List<List<Block>> columns)
    {
        List<Block> row = [];
        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i] is [Divider line] && line.Box.Height > line.Box.Width && i + 1 < columns.Count)
            {
                var content = Cut(columns[++i]);
                row.Add(new Ruled(Box.Around([line.Box, content.Box]), content, line, row.Count > 0));
            }
            else row.Add(Cut(columns[i]));
        }
        return row;
    }

    /// <param name="least">What stays empty between two groups.</param>
    public static List<List<Block>> Split(IReadOnlyList<Block> blocks, Func<Box, (double Start, double End)> side, double least)
    {
        List<List<Block>> groups = [];
        var end = double.NegativeInfinity;
        foreach (var block in blocks.OrderBy(b => side(b.Box).Start))
        {
            var (start, blockEnd) = side(block.Box);
            // Two thin lines at the same level overlap by less than two lines of text do.
            if (groups.Count == 0 || start - end >= Math.Max(least, (start - blockEnd) / 2)) groups.Add([]);
            groups[^1].Add(block);
            end = Math.Max(end, blockEnd);
        }
        return groups;
    }
}
