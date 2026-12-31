using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Shapes;

namespace PrinterApp.WebPages.Letters;

/// <summary>
/// Finds the plain marks that are too thick for a letter and too small for an area of color, such as a square, a bar or the solid part of a stamp.
/// Next to them, the color behind looks like their own: they have to be compared with what is farther.
/// </summary>
internal static class SolidInk
{
    /// <summary>How many times smaller the page is made: the color behind is then looked for as many times farther.</summary>
    private const int Farther = 3;

    /// <summary>In CSS pixels. A lower area is as small as what is looked for.</summary>
    private const double Low = 60;

    /// <summary>In CSS pixels: the corners of an area are not seen as sharp as they are.</summary>
    private const double Corner = 14;

    /// <param name="shapes">With those that are inside of others.</param>
    /// <returns>Two pixels for each CSS pixel.</returns>
    public static Bits Find(SheetViews views, IReadOnlyList<Shape> shapes, double contrast, CancellationToken cancellation)
    {
        var colors = views.Colors;
        var behind = MedianFilter.Apply(AreaResampler.Resize(colors, Math.Max(1, colors.Width / Farther), Math.Max(1, colors.Height / Farther), cancellation), cancellation);
        var solid = new Bits(views.Fine.Width, views.Fine.Height);
        for (var y = 0; y < solid.Height; y++)
            for (var x = 0; x < solid.Width; x++)
                solid[x, y] = colors.Near(x / 2, y / 2).Apart(behind.Near(x / 2 / Farther, y / 2 / Farther)) > contrast;

        foreach (var shape in shapes)
        {
            if (shape is Photo || shape is Fill && Math.Min(shape.Box.Width, shape.Box.Height) < Low) ShapeEraser.Clear(solid, shape.Box, Farther);
            else if (shape is Fill fill)
            {
                ClearPlain(solid, colors, fill, contrast);
                foreach (var x in new[] { fill.Box.X, fill.Box.Right - Corner })
                    foreach (var y in new[] { fill.Box.Y, fill.Box.Bottom - Corner }) ShapeEraser.Clear(solid, new(x, y, Corner, Corner), Farther);
            }
        }
        return solid;
    }

    /// <summary>Near the edge of an area, what is farther is not its color.</summary>
    private static void ClearPlain(Bits solid, PixelImage colors, Fill fill, double contrast)
    {
        var box = fill.Box.Doubled();
        for (var y = Math.Max(0, (int)box.Y); y < Math.Min(solid.Height, box.Bottom); y++)
            for (var x = Math.Max(0, (int)box.X); x < Math.Min(solid.Width, box.Right); x++)
                if (solid[x, y] && (colors.Near(x / 2, y / 2).Apart(fill.Color) <= contrast || fill.Gradient is not null)) solid[x, y] = false;
    }
}
