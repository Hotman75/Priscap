using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Shapes;

/// <summary>A color that changes by even steps from one edge to the other. A photo never does so all over.</summary>
internal sealed class GradientFit
{
    /// <summary>How far a pixel may be from the plane.</summary>
    private const double Tolerance = 8;

    private const int EnoughPixels = 40_000;

    /// <summary>For each part of the color: what one pixel down adds, what one pixel to the right adds, and the start.</summary>
    private readonly double[][] _parts;

    private readonly int _width, _height;

    private GradientFit(double[][] parts, int width, int height) => (_parts, _width, _height) = (parts, width, height);

    public Shade this[int x, int y] => new(Part(0, x, y), Part(1, x, y), Part(2, x, y));

    public Gradient Direction()
    {
        var (middle, half) = (_width / 2, _height / 2);
        var (top, bottom, left, right) = (this[middle, 0], this[middle, _height - 1], this[0, half], this[_width - 1, half]);
        return top.Apart(bottom) >= left.Apart(right) ? new(true, top, bottom) : new(false, left, right);
    }

    /// <param name="colors">Of the shape, from its top left corner.</param>
    /// <returns>Null when the colors do not change evenly.</returns>
    public static GradientFit? Of(Func<int, int, Shade> colors, Bits shape)
    {
        List<(int X, int Y, Shade Color)> all = [];
        var step = 1 + (int)Math.Sqrt((double)shape.Width * shape.Height / EnoughPixels);
        for (var y = 0; y < shape.Height; y += step)
            for (var x = 0; x < shape.Width; x += step)
                if (shape[x, y]) all.Add((x, y, colors(x, y)));
        var kept = all;
        GradientFit? fit = null;
        // What is written on it is put aside, little by little.
        for (var i = 0; i < 4; i++)
        {
            if (kept.Count < all.Count / 2 || Solve(kept, shape.Width, shape.Height) is not { } better) return null;
            fit = better;
            var limit = Math.Max(Tolerance, all.Select(Error).Order().ElementAt(all.Count * 6 / 10));
            kept = [.. all.Where(p => Error(p) < limit)];
        }
        return all.Count(p => Error(p) < Tolerance) > all.Count * 0.6 ? fit : null;

        double Error((int X, int Y, Shade Color) pixel) => fit![pixel.X, pixel.Y].Apart(pixel.Color);
    }

    private double Part(int part, int x, int y) => Math.Clamp(_parts[part][0] * y + _parts[part][1] * x + _parts[part][2], 0, 255);

    /// <summary>The least squares, about the middle of the pixels.</summary>
    private static GradientFit? Solve(List<(int X, int Y, Shade Color)> pixels, int width, int height)
    {
        if (pixels.Count < 3) return null;
        var (mx, my) = (pixels.Average(p => (double)p.X), pixels.Average(p => (double)p.Y));
        var (xx, yy, xy) = (pixels.Sum(p => (p.X - mx) * (p.X - mx)), pixels.Sum(p => (p.Y - my) * (p.Y - my)), pixels.Sum(p => (p.X - mx) * (p.Y - my)));
        var scale = xx * yy - xy * xy;
        if (scale <= 0) return null;
        return new([Plane(s => s.Red), Plane(s => s.Green), Plane(s => s.Blue)], width, height);

        double[] Plane(Func<Shade, double> part)
        {
            var mean = pixels.Average(p => part(p.Color));
            var (xv, yv) = (pixels.Sum(p => (p.X - mx) * (part(p.Color) - mean)), pixels.Sum(p => (p.Y - my) * (part(p.Color) - mean)));
            var (down, right) = ((yv * xx - xv * xy) / scale, (xv * yy - yv * xy) / scale);
            return [down, right, mean - down * my - right * mx];
        }
    }
}
