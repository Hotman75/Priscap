namespace PrinterApp.Imaging.Ink;

/// <summary>
/// Where a side is filled, and how darkly. It is made once from the whole side at its own resolution: the
/// preview and the print, drawn at once or in bands, then lighten the same places.
/// </summary>
public sealed class SolidMap
{
    /// <summary>The resolution at which to draw the side for <see cref="From"/>.</summary>
    public const double DotsPerInch = 144;

    /// <summary>In cells: about 2.6 mm. Anything thinner is text or a line.</summary>
    private const int ThinnestSolid = 15;

    /// <summary>In cells: about 0.9 mm. A solid does not spread along anything thinner, like the lines of a table.</summary>
    private const int ThinnestBranch = 5;

    /// <summary>In cells: the edge of a solid is blurred at this resolution, and must be lightened like its middle.</summary>
    private const int Overflow = 5;

    private readonly int _width;
    private readonly int _height;
    private readonly byte[] _solids;

    private SolidMap(int width, int height, byte[] solids) => (_width, _height, _solids) = (width, height, solids);

    public static SolidMap From(PixelImage side, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(side);
        var (width, height) = (side.Width, side.Height);
        var ink = new byte[width * height];
        for (var y = 0; y < height; y++)
        {
            var line = side.Line(y);
            for (var x = 0; x < width; x++) ink[y * width + x] = InkAmount.Of(line.Slice(x * side.BytesPerPixel, side.BytesPerPixel));
        }
        cancellation.ThrowIfCancellationRequested();
        // What survives an erosion is thick. It then grows back inside its own shape, but not onto the text next to it.
        var thick = SlidingWindow.Smallest(ink, width, height, ThinnestSolid);
        ClearBorder(thick, width, height, ThinnestSolid / 2);
        cancellation.ThrowIfCancellationRequested();
        var shapes = WithoutThinLights(ink, width, height, cancellation);
        shapes = SlidingWindow.Largest(SlidingWindow.Smallest(shapes, width, height, ThinnestBranch), width, height, ThinnestBranch);
        cancellation.ThrowIfCancellationRequested();
        Regrowth.Under(shapes, thick, width, height, cancellation);
        return new(width, height, SlidingWindow.Largest(thick, width, height, Overflow));
    }

    /// <summary>A line along the edge of the sheet is not thick: nothing is known of what lies beyond.</summary>
    private static void ClearBorder(byte[] cells, int width, int height, int reach)
    {
        for (var y = 0; y < height; y++)
        {
            var line = cells.AsSpan(y * width, width);
            if (y < reach || y >= height - reach || width <= 2 * reach) line.Clear();
            else
            {
                line[..reach].Clear();
                line[^reach..].Clear();
            }
        }
    }

    /// <summary>
    /// Fills the white letters of a dark background, so that a solid also reaches the inside of an "o". The
    /// white around black text is thick somewhere, and stays.
    /// </summary>
    private static byte[] WithoutThinLights(byte[] ink, int width, int height, CancellationToken cancellation)
    {
        var light = Inverted(ink);
        var thick = SlidingWindow.Smallest(light, width, height, ThinnestSolid);
        cancellation.ThrowIfCancellationRequested();
        Regrowth.Under(light, thick, width, height, cancellation);
        return Inverted(thick);
    }

    private static byte[] Inverted(byte[] cells) => Array.ConvertAll(cells, value => (byte)~value);

    /// <summary>The solids along one line of pixels.</summary>
    /// <returns>False when there is none on that line.</returns>
    internal bool Read(int line, double dotsPerInch, Span<byte> solids)
    {
        var scale = DotsPerInch / dotsPerInch;
        var (top, bottom, down) = Between(line, scale, _height);
        var above = _solids.AsSpan(top * _width, _width);
        var below = _solids.AsSpan(bottom * _width, _width);
        if (above.IndexOfAnyExcept((byte)0) < 0 && below.IndexOfAnyExcept((byte)0) < 0) return false;
        for (var x = 0; x < solids.Length; x++)
        {
            var (left, right, across) = Between(x, scale, _width);
            var upper = above[left] + (above[right] - above[left]) * across;
            var lower = below[left] + (below[right] - below[left]) * across;
            solids[x] = (byte)(upper + (lower - upper) * down + 0.5);
        }
        return true;
    }

    private static (int Before, int After, double Share) Between(int pixel, double scale, int count)
    {
        var position = Math.Clamp((pixel + 0.5) * scale - 0.5, 0, count - 1);
        var before = (int)position;
        return (before, Math.Min(before + 1, count - 1), position - before);
    }
}
