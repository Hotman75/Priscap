namespace PrinterApp.Editing.Pages;

/// <summary>
/// The part of a page that is kept, in fractions of the page as its source gives it: neither the resolution
/// nor the quarter turns change it.
/// </summary>
public sealed record CropBox
{
    /// <summary>Less than that is a slip of the mouse, and could not be drawn.</summary>
    public const double Smallest = 0.01;

    private const double Rounding = 1e-9;

    public CropBox(double left, double top, double width, double height)
    {
        Check(left, width, nameof(width));
        Check(top, height, nameof(height));
        (Left, Top, Width, Height) = (left, top, width, height);
    }

    public double Left { get; }
    public double Top { get; }
    public double Width { get; }
    public double Height { get; }

    /// <summary>The same box on the page of the source, for a box drawn on that page once turned.</summary>
    /// <param name="turns">Quarter turns of the page, clockwise, from 0 to 3.</param>
    public CropBox BeforeTurns(int turns)
    {
        var (right, bottom) = (Math.Max(0, 1 - Left - Width), Math.Max(0, 1 - Top - Height));
        return turns switch
        {
            0 => this,
            1 => new(Top, right, Height, Width),
            2 => new(right, bottom, Width, Height),
            3 => new(bottom, Left, Height, Width),
            _ => throw new ArgumentOutOfRangeException(nameof(turns)),
        };
    }

    // Written so that NaN is refused too.
    private static void Check(double start, double length, string name)
    {
        if (!(start >= 0 && length >= Smallest && start + length <= 1 + Rounding)) throw new ArgumentOutOfRangeException(name, "The box must hold inside of the page.");
    }
}
