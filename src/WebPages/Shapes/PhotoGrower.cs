using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Shapes;

/// <summary>
/// Makes a picture as large as the ink it is a part of. The loops of a signature are close enough to each other to look like a small photo, or a small area of color:
/// alone, they would hide that the rest of it is missing.
/// </summary>
internal static class PhotoGrower
{
    /// <summary>In CSS pixels. Less is the edge of the picture itself.</summary>
    private const double Least = 4;

    /// <summary>The part of a drawing that is paper. A photo has less.</summary>
    private const double Paper = 0.35;

    /// <summary>How much darker than white the paper may still be.</summary>
    private const double Dull = 20;

    /// <param name="ink">Without that of the other shapes. That of the pictures is taken away from it.</param>
    /// <param name="words">Of the page.</param>
    /// <returns>The shapes, some of them larger or taken away, and the pictures that are now much more than the shape they were found from.</returns>
    public static (IReadOnlyList<Shape> Shapes, IReadOnlyList<Photo> Pictures) Grow(IReadOnlyList<Shape> shapes, SheetViews views, Bits ink, Box[] words)
    {
        var blobs = new Blobs(ink);
        List<Photo> pictures = [];
        Shape[] kept = [.. shapes.Select(Grow).OfType<Shape>()];
        pictures = Join(pictures);
        ShapeEraser.Erase(ink, [.. ShapeFinder.WithInner(kept).Where(CanGrow), .. pictures]);
        return (kept, pictures);

        // Null when it became another picture.
        Shape? Grow(Shape shape)
        {
            if (!CanGrow(shape)) return shape is Fill fill ? fill with { Children = [.. fill.Children.Select(Grow).OfType<Shape>()] } : shape;
            var whole = Box.Around([shape.Box, .. blobs.Under(shape.Box.Doubled()).Select(b => b.Box.Halved()).Where(b => !shape.Box.Holds(b, Least))]);
            if (whole == shape.Box) return shape;
            var hasWords = words.Any(w => whole.HoldsMiddleOf(w) && !shape.Box.HoldsMiddleOf(w));
            // It would show again what is written next to it: what touches a real photo is looked at alone.
            if (hasWords && shape is Photo && !IsDrawing(shape.Box)) return shape;
            if (whole.Area > 2 * shape.Box.Area || hasWords)
            {
                pictures.Add(new(whole, IsUnread: true));
                return null;
            }
            return shape is Photo ? shape with { Box = whole } : shape;
        }

        // Between its lines, there is the paper.
        bool IsDrawing(Box box)
        {
            var (place, count) = (box.Doubled(), 0);
            for (var y = 0; y < place.Height; y++)
                for (var x = 0; x < place.Width; x++)
                    if (views.Fine.Near(place.X + x, place.Y + y).Lowest > PaperWhitening.White - Dull) count++;
            return count > Paper * place.Area;
        }
    }

    public static bool CanGrow(Shape shape) => shape is Photo { IsUnread: false } || shape is Fill && ShapeEraser.IsSmall(shape.Box);

    /// <summary>Two parts of the same ink.</summary>
    private static List<Photo> Join(List<Photo> pictures)
    {
        List<Photo> joined = [];
        foreach (var picture in pictures.OrderByDescending(p => p.Box.Area))
            if (!joined.Any(j => j.Box.Holds(picture.Box))) joined.Add(picture);
        return joined;
    }
}
