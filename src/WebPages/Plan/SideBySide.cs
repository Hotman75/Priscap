namespace PrinterApp.WebPages.Plan;

/// <summary>
/// Finds the columns whose lines happen to be level, such as the programs of two days. Cut into bands first, their lines would be mixed.
/// </summary>
internal static class SideBySide
{
    /// <summary>In CSS pixels, between two columns.</summary>
    private const double Gutter = 12;

    /// <summary>In CSS pixels, between two lines that start at the same place.</summary>
    private const double SameStart = 6;

    /// <summary>The part of its column that a line under a heading goes over.</summary>
    private const double UnderHeading = 0.8;

    private const int LeastBands = 3;

    /// <param name="bands">From the top to the bottom.</param>
    /// <returns>The first of the bands, how many they are, and the columns they make together. Null when they are rows.</returns>
    public static (int First, int Count, List<List<Block>> Columns)? Find(List<List<Block>> bands)
    {
        for (var first = 0; first < bands.Count; first++)
        {
            var count = 1;
            while (first + count < bands.Count && Split(bands, first, count + 1).Count > 1) count++;
            if (count < LeastBands) continue;
            var columns = Split(bands, first, count);
            if (HaveOwnLines(bands.GetRange(first, count), columns)) return (first, count, columns);
            for (var i = 1; i < columns.Count; i++)
            {
                List<Block>[] sides = [[.. columns.Take(i).SelectMany(c => c)], [.. columns.Skip(i).SelectMany(c => c)]];
                if (AreAlike(Starts(sides[0]), Starts(sides[1]))) return (first, count, [.. sides]);
            }
        }
        return null;
    }

    private static List<List<Block>> Split(List<List<Block>> bands, int first, int count) =>
        LayoutCutter.Split([.. bands.Skip(first).Take(count).SelectMany(b => b)], b => (b.X, b.Right), Gutter);

    /// <summary>A line under each heading, and none between them: in a form, there would be others under it.</summary>
    private static bool HaveOwnLines(List<List<Block>> bands, List<List<Block>> columns) =>
        columns.Count > 1 && bands.Count(b => b.Any(IsLevel)) == 1
        && columns.Where(c => c.Any(b => b is not Divider)).Select(c => (Lines: c.Count(IsLevel), Line: c.Find(IsLevel), Box.Around(c.Select(b => b.Box)).Width))
            .All(c => c.Lines == 1 && c.Line!.Box.Width >= UnderHeading * c.Width);

    private static bool IsLevel(Block block) => block is Divider && block.Box.Width > block.Box.Height;

    /// <summary>Where at least two of the blocks start, from the left.</summary>
    private static double[] Starts(List<Block> side)
    {
        List<List<double>> groups = [];
        foreach (var x in side.Where(b => b is not Divider).Select(b => b.Box.X).Order())
        {
            if (groups.Count > 0 && x - groups[^1][0] < SameStart) groups[^1].Add(x);
            else groups.Add([x]);
        }
        return [.. groups.Where(g => g.Count > 1).Select(g => g[0])];
    }

    /// <summary>The same thing twice: each side has its own columns, as far from each other.</summary>
    private static bool AreAlike(double[] left, double[] right) =>
        left.Length > 1 && right.Length >= left.Length
        && left.Zip(right).All(p => Math.Abs(p.First - left[0] - (p.Second - right[0])) < SameStart)
        // Columns at even steps are those of a single table.
        && Math.Abs(right[0] - left[^1] - (left[^1] - left[^2])) > 2 * SameStart;
}
