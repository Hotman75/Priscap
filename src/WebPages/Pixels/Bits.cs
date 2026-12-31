namespace PrinterApp.WebPages.Pixels;

/// <summary>A yes or a no for each pixel. Outside of it, all is no.</summary>
internal sealed class Bits(int width, int height)
{
    private readonly bool[] _bits = new bool[width * height];

    public int Width { get; } = width;

    public int Height { get; } = height;

    public ref bool this[int x, int y] => ref _bits[y * Width + x];

    public Bits Copy()
    {
        var copy = new Bits(Width, Height);
        _bits.CopyTo(copy._bits, 0);
        return copy;
    }

    /// <summary>Says yes wherever the other one does.</summary>
    /// <param name="other">Of the same size.</param>
    public void Add(Bits other)
    {
        for (var i = 0; i < _bits.Length; i++) _bits[i] |= other._bits[i];
    }

    /// <summary>Says no to all of a place. It may be partly outside.</summary>
    public void Clear(int left, int top, int right, int bottom)
    {
        (left, right) = (Math.Max(0, left), Math.Min(Width, right));
        for (var y = Math.Max(0, top); y < Math.Min(Height, bottom) && right > left; y++) _bits.AsSpan(y * Width + left, right - left).Clear();
    }

    public int Count() => _bits.Count(b => b);

    /// <summary>Keeps only what a square of that side can cover, whole.</summary>
    /// <param name="side">Odd.</param>
    public Bits Open(int side) => Erode(side).Slide(side / 2, side / 2, 1);

    /// <param name="side">Odd.</param>
    public Bits Erode(int side) => Slide(side / 2, side / 2, side);

    /// <summary>Closes the gaps of one pixel. What is there grows by one pixel to the right and to the bottom.</summary>
    public Bits Thicken() => Slide(1, 0, 1);

    /// <param name="least">How many are needed among the pixels of a line that are within reach, then of a column.</param>
    private Bits Slide(int before, int after, int least)
    {
        var across = new Bits(Width, Height);
        for (var y = 0; y < Height; y++)
        {
            var count = 0;
            for (var x = -after; x < Width; x++)
            {
                if (x + after < Width && this[x + after, y]) count++;
                if (x - before - 1 >= 0 && this[x - before - 1, y]) count--;
                if (x >= 0) across[x, y] = count >= least;
            }
        }
        var both = new Bits(Width, Height);
        var counts = new int[Width];
        for (var y = -after; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (y + after < Height && across[x, y + after]) counts[x]++;
                if (y - before - 1 >= 0 && across[x, y - before - 1]) counts[x]--;
                if (y >= 0) both[x, y] = counts[x] >= least;
            }
        }
        return both;
    }
}
