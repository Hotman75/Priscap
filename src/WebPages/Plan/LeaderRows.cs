using PrinterApp.WebPages.Letters;
using PrinterApp.WebPages.Shapes;

namespace PrinterApp.WebPages.Plan;

/// <summary>Puts on one line what a dotted line leads from, and what it leads to.</summary>
internal static class LeaderRows
{
    /// <summary>In CSS pixels, from the end of the dots to a text.</summary>
    private const double Farthest = 24;

    /// <param name="segments">What is put on such a line is taken away from them.</param>
    /// <param name="shapes">The dotted lines, and the pictures that they lead to, are taken away.</param>
    /// <remarks>Those inside of another shape are left for when its own content is planned.</remarks>
    public static IEnumerable<Row> Find(List<Segment> segments, List<Shape> shapes)
    {
        foreach (var leader in shapes.OfType<Rule>().Where(r => r.IsDotted && !shapes.Any(s => s is Fill or Frame && s.Box.Holds(r.Box))).ToArray())
        {
            shapes.Remove(leader);
            List<Block> line = [new Divider(leader.Box, leader.Line, leader.Thickness, true)];
            if (Take(b => leader.Box.X - b.Right) is { } before) line.Insert(0, before);
            if (Take(b => b.X - leader.Box.Right) is { } after) line.Add(after);
            yield return new(Box.Around(line.Select(b => b.Box)), line);

            Block? Take(Func<Box, double> gap)
            {
                if (segments.Where(s => IsNear(s.Box)).MinBy(s => gap(s.Box)) is { } text)
                {
                    segments.Remove(text);
                    return PassageBuilder.Describe([text]) with { Lines = [text.MarkedText], Dot = null };
                }
                if (shapes.OfType<Photo>().Where(p => p.IsUnread && IsNear(p.Box)).MinBy(p => gap(p.Box)) is not { } picture) return null;
                shapes.Remove(picture);
                return new Picture(picture.Box, "", true);

                // The dots stand at the foot of the letters.
                bool IsNear(Box box) => gap(box) is > -4 and < Farthest && leader.Box.MiddleY > box.Y && leader.Box.MiddleY < box.Bottom + 0.5 * box.Height;
            }
        }
    }
}
