namespace PrinterApp.TextEdit;

/// <summary>How much ink there is at each pixel, from 0 to 1.</summary>
internal sealed class Mask(int width, int height)
{
    private readonly float[] _ink = new float[width * height];

    public int Width { get; } = width;

    public int Height { get; } = height;

    public ref float this[int x, int y] => ref _ink[y * Width + x];

    public float Or0(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height ? 0 : _ink[y * Width + x];

    public Span<float> Row(int y) => _ink.AsSpan(y * Width, Width);

    public float Total => _ink.Sum();

    /// <summary>What is darker than that, as a box. Null if nothing is.</summary>
    public InkBox? FindInk(float above, int left, int right)
    {
        var (x0, x1, y0, y1) = (int.MaxValue, -1, int.MaxValue, -1);
        for (var y = 0; y < Height; y++)
        {
            for (var x = Math.Max(0, left); x < Math.Min(Width, right); x++)
            {
                if (_ink[y * Width + x] <= above) continue;
                (x0, x1, y0, y1) = (Math.Min(x0, x), Math.Max(x1, x), Math.Min(y0, y), Math.Max(y1, y));
            }
        }
        return x1 < 0 ? null : new(x0, y0, x1 + 1, y1 + 1);
    }

    /// <summary>As the lens of a scanner does.</summary>
    public Mask Soften(double sigma)
    {
        var reach = (int)Math.Ceiling(sigma * 3);
        var weights = Enumerable.Range(-reach, 2 * reach + 1).Select(i => (float)Math.Exp(-i * i / (2 * sigma * sigma))).ToArray();
        var sum = weights.Sum();
        for (var i = 0; i < weights.Length; i++) weights[i] /= sum;
        return Blur(Blur(this, weights, reach, 1, 0), weights, reach, 0, 1);
    }

    private static Mask Blur(Mask from, float[] weights, int reach, int dx, int dy)
    {
        var to = new Mask(from.Width, from.Height);
        for (var y = 0; y < from.Height; y++)
        {
            for (var x = 0; x < from.Width; x++)
            {
                var ink = 0f;
                for (var i = -reach; i <= reach; i++) ink += weights[i + reach] * from.Or0(x + i * dx, y + i * dy);
                to[x, y] = ink;
            }
        }
        return to;
    }
}

/// <summary>The right and the bottom are the first pixels without ink.</summary>
internal readonly record struct InkBox(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;
}
