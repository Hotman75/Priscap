using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Shapes;

/// <summary>Takes away the ink that the shapes of a page explain: what is left was drawn by something else.</summary>
internal static class ShapeEraser
{
    /// <summary>In CSS pixels, on both sides of a line.</summary>
    private const double Margin = 2;

    /// <summary>In CSS pixels. Smaller, a shape is a bullet, an icon or a box to tick: all of it is taken away.</summary>
    private const double Small = 40;

    /// <param name="ink">Two pixels for each CSS pixel.</param>
    public static void Erase(Bits ink, IEnumerable<Shape> shapes)
    {
        foreach (var shape in shapes)
        {
            if (shape is Photo or Rule || IsSmall(shape.Box)) Clear(ink, shape.Box, 2 * Margin);
            else if (shape is Grid grid) EraseLines(ink, grid);
            else if (shape is Frame frame) EraseEdge(ink, frame.Box, frame.Radius, frame.Thickness);
            else if (shape is Fill fill) EraseEdge(ink, fill.Box, fill.Radius, 0);
        }
    }

    public static bool IsSmall(Box box) => box.Width < Small && box.Height < Small;

    public static void Clear(Bits ink, Box box, double margin) => ink.Clear(
        (int)Math.Floor((box.X - margin) * 2), (int)Math.Floor((box.Y - margin) * 2), (int)Math.Ceiling((box.Right + margin) * 2), (int)Math.Ceiling((box.Bottom + margin) * 2));

    private static void EraseLines(Bits ink, Grid grid)
    {
        foreach (var x in grid.Columns) Clear(ink, new(x, grid.Box.Y, 0, grid.Box.Height), Margin);
        foreach (var y in grid.Rows) Clear(ink, new(grid.Box.X, y, grid.Box.Width, 0), Margin);
        EraseEdge(ink, grid.Box, 0, 0);
    }

    private static void EraseEdge(Bits ink, Box box, double radius, double thickness)
    {
        var margin = Margin + thickness;
        Clear(ink, box with { Width = 0 }, margin);
        Clear(ink, box with { Height = 0 }, margin);
        Clear(ink, box with { X = box.Right, Width = 0 }, margin);
        Clear(ink, box with { Y = box.Bottom, Height = 0 }, margin);
        radius = Math.Min(radius, Math.Min(box.Width, box.Height) / 2);
        foreach (var x in new[] { box.X, box.Right - radius })
            foreach (var y in new[] { box.Y, box.Bottom - radius }) Clear(ink, new(x, y, radius, radius), Margin);
    }
}
