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

    public static SpreadsheetPage Build(PagePlan plan) =>
        new([.. Arrange(plan.Blocks).SelectMany((r, i) => r.IsApart && i > 0 ? (IReadOnlyList<SpreadsheetCell?>[])[[], r.Cells] : [r.Cells])], plan.IsRightToLeft);

    /// <param name="blocks">In no order, as they were found.</param>
    private static List<SheetRow> Arrange(IReadOnlyList<Block> blocks) => blocks.Count == 0 ? [] : RowsOf(LayoutCutter.Cut(blocks));

    private static List<SheetRow> PileUp(IEnumerable<Block> blocks)
    {
        List<SheetRow> rows = [];
        Block? last = null;
        foreach (var block in blocks)
        {
            var added = RowsOf(block);
            if (added.Count == 0) continue;
            if (block is Table totals && last is Table above) added = [.. added.Select(r => r with { Cells = [.. new SpreadsheetCell?[ColumnsBefore(totals, above)], .. r.Cells] })];
            if (last is not null && (block is Table || last is Table || block.Box.Y - last.Box.Bottom > Gap)) added[0] = added[0] with { IsApart = true };
            rows.AddRange(added);
            last = block;
        }
        return rows;
    }

    /// <summary>The totals under a table stand under its last columns, as on the paper.</summary>
    private static int ColumnsBefore(Table totals, Table above) =>
        Math.Abs(totals.Box.Right - above.Box.Right) < SameEnd ? Math.Max(0, above.Columns.Count - totals.Columns.Count) : 0;

    private static List<SheetRow> RowsOf(Block block) => block switch
    {
        Passage passage => Texts(passage),
        Listing list => [.. list.Items.SelectMany(i => Texts(i, "• "))],
        Table table => TableRows.Of(table),
        Field field => field.Label is { } label ? Texts(label) : [],
        // Without its box: whether a pen ticked it is not known.
        Tick tick => tick.Label is { } label ? Texts(label) : [],
        Button button => [Alone(button.Box, new(button.Text))],
        Area area => Arrange(area.Content),
        Pile pile => PileUp(pile.Content),
        Ruled ruled => RowsOf(ruled.Content),
        Row row => SheetRow.SideBySide(row.Content.Select(RowsOf)),
        // A photo has no place in a cell. What was read in it has.
        Picture picture => picture.IsUnread || picture.HasUnread || picture.Text.Length > 0 ? [Alone(picture.Box, new(picture.Text, IsDoubtful: picture.IsUnread || picture.HasUnread))] : [],
        _ => [],
    };

    private static SheetRow Alone(Box box, SpreadsheetCell cell) => new(box.MiddleY, box.Height, [cell]);

    /// <summary>A row for each line of the paper: a whole paragraph in one cell would go far out of the sheet.</summary>
    private static List<SheetRow> Texts(Passage passage, string before = "")
    {
        var height = passage.Box.Height / passage.Lines.Count;
        return [.. passage.Lines.Select((line, i) => new SheetRow(passage.Box.Y + (i + 0.5) * height, height, [new(i == 0 ? before + line : line, IsBold: passage.Look.IsBold)]))];
    }
}
