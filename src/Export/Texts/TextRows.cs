namespace PrinterApp.Export.Texts;

/// <summary>
/// Puts the rows of a table back together. Its columns are often read one after the other, as those of a newspaper:
/// the text of a newspaper must stay so, the cells of a table must not.
/// </summary>
internal static class TextRows
{
    /// <summary>In sizes of letter: a column that is less wide holds no running text.</summary>
    private const double RunningWidth = 14;

    /// <summary>In sizes of letter, from one row of a table to the next.</summary>
    private const double LongestStep = 4;

    /// <summary>The part by which the size of a short row may be misread.</summary>
    private const double MisreadSize = 0.3;

    /// <param name="lines">In the order they are read.</param>
    public static List<TextLine> Of(List<TextLine> lines)
    {
        List<Cell> cells = [];
        foreach (var line in lines)
        {
            var column = ColumnOf(line, lines);
            var isWide = column.Count(l => l.Trail - l.Lead > l.Size * RunningWidth) * 3 >= column.Count;
            if (!isWide || !IsRunningText(column)) cells.Add(new(line, isWide));
        }
        var rows = FindRows([.. cells.OrderBy(c => c.Line.Foot)]);
        if (rows.All(r => r.Count == 1)) return lines;

        var kept = lines.ToList();
        foreach (var table in FindTables(rows))
        {
            HashSet<TextLine> members = new(table.SelectMany(r => r), ReferenceEqualityComparer.Instance);
            var at = kept.FindIndex(members.Contains);
            kept.RemoveAll(members.Contains);
            kept.InsertRange(at, SameSize([.. table.Select(Join)]));
        }
        return kept;
    }

    /// <summary>Lines at the same height, side by side. Two wide columns are two texts, whatever their heights.</summary>
    private static List<List<TextLine>> FindRows(List<Cell> cells)
    {
        List<List<Cell>> rows = [];
        foreach (var cell in cells)
        {
            var row = rows.LastOrDefault(r => r.All(c => IsSameRow(c.Line, cell.Line)) && !(cell.IsWide && r.Any(c => c.IsWide)));
            if (row is null) rows.Add([cell]);
            else row.Add(cell);
        }
        return [.. rows.Select(r => r.ConvertAll(c => c.Line))];
    }

    private static bool IsSameRow(TextLine one, TextLine other) =>
        Math.Abs(one.Foot - other.Foot) < Math.Min(one.Size, other.Size) / 2 && (one.Trail <= other.Lead || other.Trail <= one.Lead);

    /// <summary>Rows that follow each other, from the first that has several cells to the last.</summary>
    private static IEnumerable<List<List<TextLine>>> FindTables(List<List<TextLine>> rows)
    {
        List<List<TextLine>> table = [];
        foreach (var row in rows)
        {
            if (table.Count > 0 && row[0].Foot - table[^1][0].Foot > row[0].Size * LongestStep)
            {
                if (Trimmed(table) is { Count: > 0 } ended) yield return ended;
                table = [];
            }
            if (table.Count > 0 || row.Count > 1) table.Add(row);
        }
        if (Trimmed(table) is { Count: > 0 } last) yield return last;

        static List<List<TextLine>> Trimmed(List<List<TextLine>> rows) => rows[..(rows.FindLastIndex(r => r.Count > 1) + 1)];
    }

    /// <summary>The lines that start at the same place, as long as they follow each other.</summary>
    private static List<TextLine> ColumnOf(TextLine line, List<TextLine> lines)
    {
        List<TextLine> column = [.. lines.Where(l => Math.Abs(l.Lead - line.Lead) < line.Size * 2).OrderBy(l => l.Foot)];
        var first = column.FindIndex(l => ReferenceEquals(l, line));
        var last = first;
        while (first > 0 && column[first].Foot - column[first - 1].Foot < line.Size * LongestStep) first--;
        while (last < column.Count - 1 && column[last + 1].Foot - column[last].Foot < line.Size * LongestStep) last++;
        return column[first..(last + 1)];
    }

    /// <summary>Its lines mostly go to the end of the column, as only text that wraps does.</summary>
    private static bool IsRunningText(List<TextLine> column)
    {
        var end = column.Max(l => l.Trail);
        return column.Count > 1 && column.Count(l => l.Trail > end - l.Size * 3) * 2 >= column.Count;
    }

    private static TextLine Join(List<TextLine> row)
    {
        if (row.Count == 1) return row[0];
        List<TextLine> cells = [.. row.OrderBy(c => c.Lead)];
        return new([.. cells.SelectMany(c => c.Parts)], cells[0].Lead, cells[^1].Trail, cells.Average(c => c.Foot), Middle(cells.Select(c => c.Size)), cells[0].FirstWord, cells[0].IsRightToLeft);
    }

    /// <summary>The rows of a table are written alike: a comma or a number alone makes the height of one of them say otherwise. A title between them keeps its own size.</summary>
    private static List<TextLine> SameSize(List<TextLine> rows)
    {
        var usual = Middle(rows.Select(r => r.Size));
        return rows.ConvertAll(r => r.Parts.Count > 1 && Math.Abs(r.Size - usual) <= usual * MisreadSize ? r with { Size = usual } : r);
    }

    private static double Middle(IEnumerable<double> sizes)
    {
        List<double> sorted = [.. sizes.Order()];
        return sorted[sorted.Count / 2];
    }

    /// <param name="IsWide">Whether its column is wide enough for running text.</param>
    private sealed record Cell(TextLine Line, bool IsWide);
}
