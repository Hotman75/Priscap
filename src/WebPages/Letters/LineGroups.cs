namespace PrinterApp.WebPages.Letters;

/// <summary>Joins the letters that stand next to each other on a line, before anything is read.</summary>
internal sealed class LineGroups
{
    /// <summary>In CSS pixels: groups are looked up by rows of that height, for a page with very many pieces.</summary>
    private const int RowHeight = 16;

    /// <summary>In heights of the line.</summary>
    private const double Space = 0.8;

    private readonly List<Box> _groups = [];
    private readonly Dictionary<int, List<int>> _rows = [];

    /// <param name="pieces">From the left.</param>
    /// <param name="isTaken">Whether something else is already there: a group does not go over it.</param>
    public LineGroups(IEnumerable<Box> pieces, Predicate<Box> isTaken)
    {
        foreach (var box in pieces)
        {
            var near = RowsOf(box).SelectMany(r => _rows.GetValueOrDefault(r) ?? []).Distinct().Order()
                .Where(i => _groups[i] is var g && box.Y < g.Bottom && box.Bottom > g.Y && box.X - g.Right < Space * Math.Max(g.Height, box.Height))
                .Select(i => (int?)i).FirstOrDefault(i => !isTaken(Box.Around([_groups[i!.Value], box])));
            var index = near ?? _groups.Count;
            if (near is null) _groups.Add(box);
            else _groups[index] = Box.Around([_groups[index], box]);
            foreach (var row in RowsOf(_groups[index]))
            {
                if (!_rows.TryGetValue(row, out var there)) _rows[row] = there = [];
                if (!there.Contains(index)) there.Add(index);
            }
        }
    }

    public IReadOnlyList<Box> All => _groups;

    private static IEnumerable<int> RowsOf(Box box)
    {
        var first = (int)(box.Y / RowHeight);
        return Enumerable.Range(first, (int)(box.Bottom / RowHeight) - first + 1);
    }
}
