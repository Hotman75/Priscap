using PrinterApp.WebPages.Letters;

namespace PrinterApp.WebPages.Plan;

/// <summary>Tells the lines that end on purpose, such as those of an address, from those that had no room left.</summary>
/// <param name="place">Where the text stands: the page, or a shape.</param>
/// <param name="others">What stands around it.</param>
internal sealed class LineEnds(Box place, IReadOnlyList<Box> others)
{
    /// <summary>In letters. The lines of a longer text go up to the edge of their column.</summary>
    private const int LongestShort = 32;

    /// <summary>In sizes of the letters.</summary>
    private const double Space = 0.28, Slack = 0.6, WideSlack = 3, AtEnd = 10;

    /// <summary>In CSS pixels: what a text may leave between its column and the edge of its place.</summary>
    private const double WidestMargin = 60;

    /// <returns>The numbers of these lines. The last line is not one of them.</returns>
    public IReadOnlyList<int> Find(IReadOnlyList<Segment> lines)
    {
        if (lines.Count < 2) return [];
        var around = Box.Around(lines.Select(l => l.Box));
        var size = lines[0].Look.Size;
        var areShort = lines.All(l => l.Length <= LongestShort);
        var room = areShort ? FindEdge(around) : 0;
        // Lines set against the end of the page, far from anything before them, do not show how wide their column is.
        var isAtEnd = areShort && FindRoomBefore(around) > AtEnd * size;
        return [.. Enumerable.Range(0, lines.Count - 1).Where(IsEnd)];

        bool IsEnd(int i)
        {
            var next = lines[i + 1].Words[0];
            var end = lines[i].Box.Right + Space * size + next.Box.Width;
            // A sentence goes on.
            var isStart = !char.IsLower(next.Text[0]);
            return end + Slack * size < around.Right || isStart && (isAtEnd || end + WideSlack * size < room);
        }
    }

    private double FindRoomBefore(Box text) =>
        text.X - others.Where(o => o.Right < text.X + 1 && o.Y < text.Bottom && o.Bottom > text.Y).Select(o => o.Right).Append(place.X).Max();

    private double FindEdge(Box text)
    {
        var edge = place.Right - Math.Min(WidestMargin, Math.Max(0, text.X - place.X));
        return others.Where(o => o.X > text.Right - 1 && o.Y < text.Bottom && o.Bottom > text.Y).Select(o => o.X).Append(edge).Min();
    }
}
