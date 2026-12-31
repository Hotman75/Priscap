using System.Text.RegularExpressions;
using PrinterApp.Export.Spreadsheets;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages.Grids;

/// <summary>Puts the cells of a table on a sheet.</summary>
internal static partial class TableRows
{
    /// <summary>In figures.</summary>
    private const int ShortestPhone = 7;

    public static List<SheetRow> Of(Table table) => [.. table.Rows.SelectMany((row, i) => HasSeveralNumbers(row) ? Split(row) : [Keep(row, table, i)])];

    /// <summary>Some tables have no line between their rows: a cell then holds all the amounts of a column.</summary>
    private static bool HasSeveralNumbers(IReadOnlyList<Cell> row) =>
        row.All(c => c.Photos is null or []) && row.Any(c => IsColumn(c) && StandsInFront(c, row));

    private static bool IsColumn(Cell cell) => cell.Lines.Count > 1 && cell.Lines.All(l => NumberReader.IsLikeNumber(l.Text)) && !IsCutNumber(cell.Lines) && !IsCutPhone(cell.Lines);

    /// <summary>"12" over "345,00 €", in a narrow column: one amount, on two lines.</summary>
    private static bool IsCutNumber(IReadOnlyList<CellLine> lines) =>
        lines.SkipLast(1).All(l => IsWhole(l.Text)) && !IsWhole(lines[^1].Text) && string.Join(' ', lines.Select(l => l.Text)) is var all && NumberReader.For([all]).Read(all) is not null;

    private static bool IsWhole(string text) => text.All(c => char.IsAsciiDigit(c) || char.IsWhiteSpace(c));

    /// <summary>"06 12 34" over "56 78": one phone, on two lines. Whole ones have as many figures each.</summary>
    private static bool IsCutPhone(IReadOnlyList<CellLine> lines)
    {
        int[] figures = [.. lines.Select(l => l.Text.Count(char.IsAsciiDigit)).Distinct()];
        return lines.Any(l => PhoneGroups().IsMatch(l.Text)) && (figures.Length > 1 || figures[0] < ShortestPhone);
    }

    /// <summary>Whether the amounts have names at their height, or other amounts when nothing in the row has a name.</summary>
    private static bool StandsInFront(Cell amounts, IReadOnlyList<Cell> row)
    {
        Cell[] others = [.. row.Where(c => c != amounts && c.Lines.Count > 0)];
        Cell[] names = [.. others.Where(c => !c.Lines.All(l => NumberReader.IsLikeNumber(l.Text)))];
        return (names.Length > 0 ? names : others).Any(c => amounts.Lines.Count(l => c.Lines.Any(o => SheetRow.IsLevel(l.Box, o.Box))) > 1);
    }

    private static List<SheetRow> Split(IReadOnlyList<Cell> row)
    {
        // An empty column has its place too: it is filled after.
        var filled = Enumerable.Range(0, row.Count).Where(i => row[i].Lines.Count > 0).ToArray();
        var rows = SheetRow.SideBySide(filled.Select(i => LinesOf(row[i])), SheetRow.SameLine).ConvertAll(level =>
        {
            var cells = Empty(row);
            for (var i = 0; i < level.Cells.Count; i++) cells[filled[i]] = level.Cells[i] ?? cells[filled[i]];
            return level with { Cells = cells };
        });
        for (var i = 0; i < row.Count; i++)
            if (row[i].Unread is { } unread) Doubt(rows, row, i, unread);
        return rows;
    }

    private static SpreadsheetCell[] Empty(IReadOnlyList<Cell> row) => [.. row.Select(c => Describe(c, "", false, false))];

    /// <summary>What could not be read may go over several rows: none of them is left as if the paper had nothing there.</summary>
    private static void Doubt(List<SheetRow> rows, IReadOnlyList<Cell> row, int column, Box unread)
    {
        var isMissing = true;
        for (var i = 0; i < rows.Count; i++)
        {
            var (middle, height) = (rows[i].Middle, rows[i].Height);
            if ((middle < unread.Y || middle > unread.Bottom) && Math.Abs(middle - unread.MiddleY) >= SheetRow.SameLine * Math.Max(height, unread.Height)) continue;
            isMissing = false;
            rows[i] = rows[i] with { Cells = [.. rows[i].Cells.Select((c, n) => n == column ? c! with { IsDoubtful = true } : c)] };
        }
        if (!isMissing) return;
        var cells = Empty(row);
        cells[column] = cells[column] with { IsDoubtful = true };
        var next = rows.FindIndex(r => r.Middle > unread.MiddleY);
        rows.Insert(next < 0 ? rows.Count : next, new(unread.MiddleY, unread.Height, cells));
    }

    private static SheetRow[] LinesOf(Cell cell) =>
        [.. cell.Lines.Select(l => new SheetRow(l.Box.MiddleY, l.Box.Height, [Describe(cell, l.Text, cell.Unread is not null, HasNumbers(l.Pieces))])).OrderBy(l => l.Middle)];

    private static SheetRow Keep(IReadOnlyList<Cell> row, Table table, int index)
    {
        Box[] places = [.. row.SelectMany(c => c.Lines.Select(l => l.Box).Concat((c.Photos ?? []).Select(p => p.Box)).Concat(c.Unread is { } unread ? [unread] : []))];
        var (middle, height) = places.Length > 0 ? (Figures.Median(places.Select(p => p.MiddleY)), Figures.Median(places.Select(p => p.Height)))
            : (table.Box.Y + (index + 0.5) * table.Box.Height / table.Rows.Count, table.RowHeight / 2);
        return new(middle, height, [.. row.Select(Join)]);
    }

    private static SpreadsheetCell Join(Cell cell)
    {
        string[] pieces = [.. (cell.Photos ?? []).Select(p => p.Text).Concat(cell.Lines.SelectMany(l => l.Pieces)).Where(t => t.Length > 0)];
        return Describe(cell, string.Join(' ', pieces), cell.Unread is not null || cell.Photos?.Any(p => p.IsUnread) == true, HasNumbers(pieces));
    }

    /// <summary>"100" over "250" is not 100 250.</summary>
    private static bool HasNumbers(IEnumerable<string> pieces) => pieces.Count(p => p.Any(char.IsDigit)) > 1;

    private static SpreadsheetCell Describe(Cell cell, string text, bool isDoubtful, bool isOnlyText) =>
        new(text, cell.Side switch { Side.End => CellSide.End, Side.Center => CellSide.Center, _ => CellSide.Unset }, cell.IsBold, true, isDoubtful) { IsOnlyText = isOnlyText };

    /// <summary>Groups that are not of three figures.</summary>
    [GeneratedRegex(@"[0-9]\s(?:[0-9]{1,2}|[0-9]{4,})(?![0-9])")]
    private static partial Regex PhoneGroups();
}
