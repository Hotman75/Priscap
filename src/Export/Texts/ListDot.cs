namespace PrinterApp.Export.Texts;

/// <summary>Finds the dot or the small square that starts an item of a list: text recognition often leaves it out.</summary>
internal static class ListDot
{
    /// <summary>Of the height of the line. More is a letter or a box to tick, less is a speck.</summary>
    private const double Smallest = 0.14, Largest = 0.62;

    /// <summary>Of the height of the line, from its foot, for the middle of the dot. The full stop of another text stands lower.</summary>
    private const double Lowest = 0.36, Highest = 0.82;

    /// <summary>The part of its own square that it fills. A ring fills less.</summary>
    private const double Fullest = 0.62;

    /// <param name="before">The empty space before a line, as high as the line.</param>
    /// <returns>Where it starts and ends, in pixels from the left. Null when there is anything else, or nothing.</returns>
    public static (int Start, int End)? In(PageInk before)
    {
        var (left, top, right, bottom, count) = (before.Width, before.Height, -1, -1, 0);
        for (var y = 0; y < before.Height; y++)
            for (var x = 0; x < before.Width; x++)
            {
                if (before[x, y] <= 0.5) continue;
                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
                count++;
            }
        if (count == 0 || left == 0 || top == 0 || right == before.Width - 1 || bottom == before.Height - 1) return null;

        // Two marks, however small, make a box that they do not fill.
        double line = before.Height;
        var (width, height) = (right - left + 1, bottom - top + 1);
        var middle = (line - (top + bottom + 1) / 2.0) / line;
        var isDot = height >= line * Smallest && height <= line * Largest && width >= height * 0.7 && width <= height * 1.4
            && middle is >= Lowest and <= Highest && count >= width * height * Fullest;
        return isDot ? (left, right + 1) : null;
    }
}
