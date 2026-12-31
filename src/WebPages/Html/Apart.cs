using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages.Html;

/// <summary>Keeps far from the start of a column what stands there on the paper, such as a signature and the name over it.</summary>
internal static class Apart
{
    /// <summary>In CSS pixels. Less is a first line that starts a little farther, or a picture with an uneven edge.</summary>
    private const double Least = 40;

    /// <summary>In CSS pixels: blocks that start as close to each other move together.</summary>
    private const double SameStart = 12;

    /// <summary>The letters of a browser are not exactly as wide as those of the paper.</summary>
    private const double Room = 1.06;

    /// <returns>Null for a block that starts with its column, that is centered, or that ends with it.</returns>
    public static Reach? Place(IReadOnlyList<Block> column, int index, Reach reach)
    {
        if (!StandsApart(column[index], reach)) return null;
        var (first, last) = (index, index);
        while (first > 0 && GoTogether(first - 1, first)) first--;
        while (last < column.Count - 1 && GoTogether(last, last + 1)) last++;
        var group = column.Skip(first).Take(last - first + 1).ToArray();
        // One start for all of them: on a phone too, they stay under each other.
        return reach with { Indent = group.Min(b => b.Box.X) - reach.Start, Kept = Math.Ceiling(group.Max(b => b.Box.Width) * Room) };

        bool GoTogether(int above, int under) =>
            StandsApart(column[above], reach) && StandsApart(column[under], reach) && Math.Abs(column[above].Box.X - column[under].Box.X) < SameStart;
    }

    private static bool StandsApart(Block block, Reach reach) =>
        block is Passage or Picture && block.Box.X - reach.Start > Least && PassageWriter.AlignmentOf(block.Box, reach) is null;
}
