using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Shapes;

/// <summary>Finds the areas of color and the photos, from the largest to those that lie inside of them.</summary>
/// <param name="colors">The page without its letters, one pixel for each CSS pixel.</param>
internal sealed class FillFinder(Sheet sheet, PixelImage colors, CancellationToken cancellation)
{
    /// <summary>In CSS pixels. Less is a letter or a thick line.</summary>
    private const int LeastWidth = 24, LeastHeight = 16, Thinnest = 9;

    /// <summary>What the noise of a scan does not reach.</summary>
    private const double Contrast = 9;

    /// <summary>The part of its box that a shape fills. A round one fills 0.78.</summary>
    private const double Fullest = 0.75;

    /// <summary>The part of a shape that has its main color: less is not a plain one.</summary>
    private const double Plain = 0.55;

    private const int Deepest = 3;

    public IReadOnlyList<Shape> Find()
    {
        var all = new Bits(colors.Width, colors.Height);
        for (var y = 0; y < all.Height; y++)
            for (var x = 0; x < all.Width; x++) all[x, y] = true;
        var paper = new Shade(PaperWhitening.White, PaperWhitening.White, PaperWhitening.White);
        return Find(0, 0, all, (_, _) => paper, 0);
    }

    /// <param name="inside">Where to look, from that corner of the page.</param>
    /// <param name="behind">The color that a shape stands out from.</param>
    private List<Shape> Find(int left, int top, Bits inside, Func<int, int, Shade> behind, int depth)
    {
        cancellation.ThrowIfCancellationRequested();
        var apart = new Bits(inside.Width, inside.Height);
        for (var y = 0; y < apart.Height; y++)
            for (var x = 0; x < apart.Width; x++)
                apart[x, y] = inside[x, y] && colors.At(left + x, top + y).Apart(behind(x, y)) > Contrast;
        var blobs = new Blobs(apart.Open(Thinnest));
        List<Shape> shapes = [];
        foreach (var blob in blobs.All)
        {
            if (blob.Width < LeastWidth || blob.Height < LeastHeight) continue;
            var whole = blobs.Whole(blob);
            if (whole.Count() < Fullest * blob.Width * blob.Height) continue;
            shapes.Add(Describe(left + blob.X, top + blob.Y, whole, depth));
        }
        return shapes;
    }

    private Shape Describe(int left, int top, Bits whole, int depth)
    {
        var box = new Box(left, top, whole.Width, whole.Height);
        var main = FindMain(left, top, whole, out var part);
        var gradient = GradientFit.Of((x, y) => colors.At(left + x, top + y), whole);
        if (gradient is null && part < Plain) return new Photo(box);
        // A slight one is seen too. Without it, a part of the area would look like another shape.
        if (gradient?.Direction() is { } ends && part >= Plain && ends.From.Apart(ends.To) < Contrast) gradient = null;
        if (gradient is not null) main = gradient[whole.Width / 2, whole.Height / 2];
        // Not its edge, whose color is mixed with what is around.
        var children = depth < Deepest ? Find(left, top, whole.Erode(5), (x, y) => gradient?[x, y] ?? main, depth + 1) : [];
        return new Fill(box, main, gradient?.Direction(), FindRadius(box, main), children);
    }

    /// <param name="part">Of the pixels that have that color.</param>
    private Shade FindMain(int left, int top, Bits whole, out double part)
    {
        var pixels = new List<byte>();
        for (var y = 0; y < whole.Height; y++)
        {
            var line = colors.Line(top + y);
            for (var x = 0; x < whole.Width; x++)
                if (whole[x, y]) pixels.AddRange(line.Slice((left + x) * 3, 3));
        }
        var all = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(pixels);
        var main = MainShade.Of(all, 12);
        var close = 0;
        for (var i = 0; i < all.Length; i += 3)
            if (main.Apart(new(all[i], all[i + 1], all[i + 2])) < 16) close++;
        part = close * 3.0 / all.Length;
        return main;
    }

    private double FindRadius(Box box, Shade main)
    {
        // The edge is half way between the colors of both sides.
        var half = colors.Near(box.MiddleX, box.Y - 6).Apart(main) / 2;
        return half < Contrast / 2 ? 0 : CornerRadius.Measure(sheet.Picture, sheet.Scale, box, s => s.Apart(main) < half);
    }
}
