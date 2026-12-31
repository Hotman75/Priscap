using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Letters;

/// <summary>
/// Copies of a small picture side by side, each of another size and on other pixels.
/// Reading the same pixels again would only give the same mistake again.
/// </summary>
internal sealed class VariedCopies
{
    /// <summary>In pixels, between two copies and around them.</summary>
    public const int Space = 80;

    /// <summary>How much larger each copy is.</summary>
    public static readonly IReadOnlyList<double> Zooms = [2, 1.85, 2.2];

    /// <summary>In pixels of the small picture, for each copy: how far its pixels are moved, to fall between those of the others.</summary>
    private static readonly double[] Shifts = [0, 0.3, 0.6];

    private readonly double[] _starts = new double[Zooms.Count];
    private readonly double _middle;
    private readonly PixelImage _part;

    /// <param name="part">In Rgb24.</param>
    public VariedCopies(PixelImage part)
    {
        _part = part;
        var (width, highest) = (Space, (int)Math.Ceiling(part.Height * Zooms.Max()));
        for (var i = 0; i < Zooms.Count; i++)
        {
            _starts[i] = width;
            width += (int)Math.Ceiling(part.Width * Zooms[i]) + Space;
        }
        (Width, Height) = (width, highest + Space * 2);
        _middle = Height / 2.0;
    }

    public static int Count => Zooms.Count;

    public int Width { get; }

    public int Height { get; }

    /// <returns>The copy that is there.</returns>
    public int CopyAt(double x) => Enumerable.Range(0, Count).MinBy(i => Math.Abs(x - _starts[i] - _part.Width * Zooms[i] / 2));

    /// <returns>That place in the small picture.</returns>
    public (double X, double Y) Find(int copy, double x, double y) => ((x - _starts[copy]) / Zooms[copy], (y - _middle) / Zooms[copy] + _part.Height / 2.0);

    public PixelImage Draw(CancellationToken cancellation)
    {
        var picture = PixelImage.Create(Width, Height, PixelFormat.Rgb24);
        var behind = MainShade.Of(_part.Pixels.Span, 16);
        var pixels = picture.Pixels.Span;
        for (var i = 0; i < pixels.Length; i += 3) (pixels[i], pixels[i + 1], pixels[i + 2]) = ((byte)behind.Red, (byte)behind.Green, (byte)behind.Blue);
        for (var copy = 0; copy < Count; copy++)
        {
            var (wide, high) = ((int)(_part.Width * Zooms[copy]), (int)(_part.Height * Zooms[copy]));
            for (var y = 0; y < high; y++)
            {
                cancellation.ThrowIfCancellationRequested();
                var line = picture.Line((int)_middle - high / 2 + y).Slice((int)_starts[copy] * 3, wide * 3);
                for (var x = 0; x < wide; x++) Mix(x / Zooms[copy] + Shifts[copy], y / Zooms[copy] + Shifts[copy], line.Slice(x * 3, 3));
            }
        }
        return picture;
    }

    /// <summary>The four pixels around that place, each as much as it is close.</summary>
    private void Mix(double x, double y, Span<byte> to)
    {
        var (left, top) = (Math.Min((int)x, _part.Width - 1), Math.Min((int)y, _part.Height - 1));
        var (across, down) = (x - (int)x, y - (int)y);
        var upper = _part.Line(top);
        var lower = _part.Line(Math.Min(top + 1, _part.Height - 1));
        var (first, second) = (left * 3, Math.Min(left + 1, _part.Width - 1) * 3);
        for (var i = 0; i < 3; i++)
            to[i] = (byte)Math.Round((upper[first + i] * (1 - across) + upper[second + i] * across) * (1 - down) + (lower[first + i] * (1 - across) + lower[second + i] * across) * down);
    }
}
