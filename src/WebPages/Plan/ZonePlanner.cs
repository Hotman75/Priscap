using PrinterApp.WebPages.Letters;
using PrinterApp.WebPages.Shapes;

namespace PrinterApp.WebPages.Plan;

/// <summary>Makes blocks of the shapes and of the texts of a zone. Their order comes later, from where they stand.</summary>
internal static class ZonePlanner
{
    /// <summary>For each part of a color.</summary>
    private const double Palest = 225;

    /// <param name="place">Of the zone.</param>
    public static List<Block> Plan(Box place, IReadOnlyList<Segment> texts, IReadOnlyList<Shape> shapes)
    {
        List<Block> blocks = [];
        var rest = texts.ToList();
        var left = shapes.OrderByDescending(s => s.Box.Area).ToList();
        foreach (var grid in left.OfType<Grid>().ToArray())
        {
            // A grid inside of another was taken with it.
            if (!left.Contains(grid)) continue;
            var table = GridReader.Read(grid, rest, left);
            blocks.Add(table);
            left.RemoveAll(s => ReferenceEquals(s, grid) || table.Box.Holds(s.Box, 4));
        }
        blocks.AddRange(LeaderRows.Find(rest, left));
        blocks.AddRange(OpenTableFinder.Find(rest, left));
        while (left.Count > 0)
        {
            var shape = left[0];
            left.RemoveAt(0);
            if (Describe(shape, rest, left) is { } block) blocks.Add(block);
        }
        blocks.AddRange(PassageBuilder.Build(rest, new(place, [.. blocks.Select(b => b.Box), .. rest.Select(r => r.Box)])));
        return LabelFinder.Join(blocks);
    }

    /// <param name="texts">Those inside of the shape are taken away.</param>
    /// <param name="shapes">Smaller ones. Those inside of the shape are taken away.</param>
    /// <returns>Null when there is nothing to show.</returns>
    private static Block? Describe(Shape shape, List<Segment> texts, List<Shape> shapes)
    {
        if (shape is Rule rule) return new Divider(rule.Box, rule.Line, rule.Thickness, false);
        // A text that such a picture goes over was read all the same.
        var isUnread = shape is Photo { IsUnread: true };
        var inside = isUnread ? [] : Take(texts, t => shape.Box.Holds(t.Box));
        var inner = Take(shapes, s => shape.Box.Holds(s.Box));
        if (Surface.Of(shape) is not { } surface)
        {
            inside = [.. inside.OrderBy(t => t.Box.Y)];
            return new Picture(shape.Box, string.Join(' ', inside.Select(t => t.MarkedText)), isUnread)
            {
                HasUnread = inner.Any(s => s is Photo { IsUnread: true }),
                Lines = [.. inside.Select(t => new PictureText(t.MarkedText, t.Dot is { } dot ? Box.Between(Math.Min(dot, t.Box.X), t.Box.Y, t.Box.Right, t.Box.Bottom) : t.Box, t.Foot, t.Look.Size))],
            };
        }

        if (shape is Fill fill) inner.AddRange(fill.Children);
        // The same outline seen twice. A photo is not an outline.
        inner.RemoveAll(s => s is not Photo && s.Box.Area >= 0.8 * shape.Box.Area);
        if (inside.Count == 0 && inner.Count == 0) return DescribeEmpty(shape, surface);
        if (inner.Count == 0 && IsButton(shape.Box, inside))
            return new Button(shape.Box, string.Join(' ', inside.Select(t => t.MarkedText)), inside[0].Look, inside[0].Color, surface);
        var content = Plan(shape.Box, inside, inner);
        var edges = shape is Fill ? Edges.Take(shape.Box, content) : Edges.None;
        return new Area(shape.Box, content, surface) { Edges = edges };
    }

    private static Block DescribeEmpty(Shape shape, Surface surface)
    {
        var box = shape.Box;
        // A small one is a mark, or an icon: its own shape matters.
        if (shape is not Frame frame) return ShapeEraser.IsSmall(box) && !IsPale(shape) ? new Picture(box, "", false) : new Area(box, [], surface);
        if (box.Width < 30 && Math.Abs(box.Width - box.Height) < 5) return new Tick(box, frame, frame.Radius > box.Width * 0.4, null);
        // A loop of a signature looks like a small frame.
        return box is { Width: > 40, Height: > 16 } ? new Field(box, frame, null) : new Picture(box, "", true);
    }

    /// <summary>Hardly seen on paper, it may also be the noise of a scan.</summary>
    private static bool IsPale(Shape shape) => shape is Fill fill && fill.Color.Lowest > Palest;

    /// <summary>One line in the middle of a small shape.</summary>
    private static bool IsButton(Box box, List<Segment> texts)
    {
        var text = Box.Around(texts.Select(t => t.Box));
        return text.Height < 1.6 * texts[0].Look.Size && box is { Height: < 70, Width: < 280 }
            && Math.Abs(text.MiddleX - box.MiddleX) < 7 && Math.Abs(text.MiddleY - box.MiddleY) < 7;
    }

    private static List<T> Take<T>(List<T> from, Predicate<T> which)
    {
        var taken = from.FindAll(which);
        from.RemoveAll(which);
        return taken;
    }
}
