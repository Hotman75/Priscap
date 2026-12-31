using PrinterApp.Export.Spreadsheets;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages.Grids;

/// <summary>Puts all that is written on a page in the cells of a sheet: what is side by side on the paper stays so.</summary>
internal static class GridBuilder
{
    /// <summary>In CSS pixels: from there, an empty row shows that two texts do not go together.</summary>
    private const double Gap = 14;

    /// <summary>In CSS pixels, between the ends of two tables that end at the same place.</summary>
    private const double SameEnd = 12;

    public static SpreadsheetPage Build(PagePlan plan) => new(Arrange(plan.Blocks), plan.IsRightToLeft);

    /// <param name="blocks">In no order, as they were found.</param>
    private static List<SpreadsheetCell?[]> Arrange(IReadOnlyList<Block> blocks) => blocks.Count == 0 ? [] : RowsOf(LayoutCutter.Cut(blocks));

    private static List<SpreadsheetCell?[]> PileUp(IEnumerable<Block> blocks)
    {
        List<SpreadsheetCell?[]> rows = [];
        Block? last = null;
        foreach (var block in blocks)
        {
            var added = RowsOf(block);
            if (added.Count == 0) continue;
            if (block is Table totals && last is Table above) added = [.. added.Select(r => (SpreadsheetCell?[])[.. new SpreadsheetCell?[ColumnsBefore(totals, above)], .. r])];
            if (last is not null && (block is Table || last is Table || block.Box.Y - last.Box.Bottom > Gap)) rows.Add([]);
            rows.AddRange(added);
            last = block;
        }
        return rows;
    }

    /// <summary>The totals under a table stand under its last columns, as on the paper.</summary>
    private static int ColumnsBefore(Table totals, Table above) =>
        Math.Abs(totals.Box.Right - above.Box.Right) < SameEnd ? Math.Max(0, above.Columns.Count - totals.Columns.Count) : 0;

    private static List<SpreadsheetCell?[]> RowsOf(Block block) => block switch
    {
        Passage passage => Texts(passage),
        Listing list => [.. list.Items.SelectMany(i => Texts(i, "• "))],
        Table table => [.. table.Rows.Select(r => r.Select(CellOf).ToArray())],
        Field field => field.Label is { } label ? Texts(label) : [],
        // Without its box: whether a pen ticked it is not known.
        Tick tick => tick.Label is { } label ? Texts(label) : [],
        Button button => [[new(button.Text)]],
        Area area => Arrange(area.Content),
        Pile pile => PileUp(pile.Content),
        Ruled ruled => RowsOf(ruled.Content),
        Row row => SideBySide(row.Content),
        // A photo has no place in a cell. What was read in it has.
        Picture picture => picture.IsUnread || picture.Text.Length > 0 ? [[new(picture.Text, IsDoubtful: picture.IsUnread)]] : [],
        _ => [],
    };

    /// <summary>A row for each line of the paper: a whole paragraph in one cell would go far out of the sheet.</summary>
    private static List<SpreadsheetCell?[]> Texts(Passage passage, string before = "") =>
        [.. passage.Lines.Select((line, i) => new SpreadsheetCell?[] { new(i == 0 ? before + line : line, IsBold: passage.Look.IsBold) })];

    private static SpreadsheetCell CellOf(Cell cell)
    {
        var text = string.Join(' ', (cell.Photos ?? []).Select(p => p.Text).Append(cell.Text).Where(t => t.Length > 0));
        var side = cell.Side switch { Side.End => CellSide.End, Side.Center => CellSide.Center, _ => CellSide.Unset };
        return new(text, side, cell.IsBold, true, cell.Unread is not null || cell.Photos?.Any(p => p.IsUnread) == true);
    }

    private static List<SpreadsheetCell?[]> SideBySide(IReadOnlyList<Block> blocks)
    {
        List<SpreadsheetCell?[]> rows = [];
        var start = 0;
        foreach (var part in blocks.Select(RowsOf).Where(p => p.Count > 0))
        {
            for (var i = 0; i < part.Count; i++)
            {
                if (i == rows.Count) rows.Add([]);
                if (part[i].Length > 0) rows[i] = [.. rows[i], .. new SpreadsheetCell?[start - rows[i].Length], .. part[i]];
            }
            start += part.Max(r => r.Length);
        }
        return rows;
    }
}
