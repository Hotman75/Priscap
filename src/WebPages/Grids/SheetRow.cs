using PrinterApp.Export.Spreadsheets;
using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Grids;

/// <summary>A row of a sheet, and where it is on the paper.</summary>
/// <param name="Height">Of its letters, in CSS pixels.</param>
/// <param name="IsApart">Whether an empty row goes before it.</param>
internal sealed record SheetRow(double Middle, double Height, IReadOnlyList<SpreadsheetCell?> Cells, bool IsApart = false)
{
    /// <summary>For the lines of a table, in heights of a letter: a value between two lines is of neither.</summary>
    public const double SameLine = 0.5;

    /// <summary>Two titles side by side are seldom at the very same height. The next line is further than that.</summary>
    private const double SameTitle = 0.75;

    /// <summary>What stands at the same height is on the same row: an amount never moves in front of another name.</summary>
    /// <param name="parts">From the start to the end of the page. The rows of each one go down.</param>
    public static List<SheetRow> SideBySide(IEnumerable<IReadOnlyList<SheetRow>> parts, double reach = SameTitle)
    {
        var columns = parts.Where(p => p.Count > 0).ToArray();
        var starts = new int[columns.Length];
        for (var i = 1; i < columns.Length; i++) starts[i] = starts[i - 1] + columns[i - 1].Max(r => r.Cells.Count);

        List<List<Part>> levels = [];
        for (var column = 0; column < columns.Length; column++) Place([.. columns[column].Select((r, n) => new Part(r, column, n == 0))], levels, reach);
        return [.. levels.Select(l => Join([.. l], starts))];
    }

    /// <summary>Each row goes with the nearest one at its height, in the order of the paper.</summary>
    private static void Place(Part[] parts, List<List<Part>> levels, double reach)
    {
        var chosen = new List<Part>?[parts.Length];
        var near = from part in Enumerable.Range(0, parts.Length)
                   from level in Enumerable.Range(0, levels.Count)
                   where levels[level].All(p => IsNear(p.Row, parts[part].Row, reach))
                   orderby levels[level].Average(p => Math.Abs(p.Row.Middle - parts[part].Row.Middle))
                   select (part, level);
        List<(int Part, int Level)> pairs = [];
        foreach (var (part, level) in near.ToArray())
        {
            if (!pairs.All(p => p.Part < part && p.Level < level || p.Part > part && p.Level > level)) continue;
            pairs.Add((part, level));
            chosen[part] = levels[level];
        }

        var from = 0;
        for (var i = 0; i < parts.Length; i++)
        {
            if (chosen[i] is { } own)
            {
                own.Add(parts[i]);
                from = levels.IndexOf(own) + 1;
                continue;
            }
            var next = chosen.Skip(i).FirstOrDefault(l => l is not null);
            var end = next is null ? levels.Count : levels.IndexOf(next);
            var at = from;
            while (at < end && levels[at][0].Row.Middle <= parts[i].Row.Middle) at++;
            levels.Insert(at, [parts[i]]);
            from = at + 1;
        }
    }

    private static bool IsNear(SheetRow one, SheetRow other, double reach) => Math.Abs(one.Middle - other.Middle) < reach * Math.Max(one.Height, other.Height);

    public static bool IsLevel(Box one, Box other) => Math.Abs(one.MiddleY - other.MiddleY) < SameLine * Math.Max(one.Height, other.Height);

    private static SheetRow Join(Part[] level, int[] starts)
    {
        List<SpreadsheetCell?> cells = [];
        foreach (var part in level)
        {
            cells.AddRange(new SpreadsheetCell?[starts[part.Column] - cells.Count]);
            cells.AddRange(part.Row.Cells);
        }
        return new(level.Average(p => p.Row.Middle), level.Max(p => p.Row.Height), cells, level.Any(p => p.Row.IsApart) && level.All(p => p.Row.IsApart || p.IsFirst));
    }

    private readonly record struct Part(SheetRow Row, int Column, bool IsFirst);
}
