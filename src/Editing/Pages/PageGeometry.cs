namespace PrinterApp.Editing.Pages;

/// <summary>
/// How a page is shown, its source being left as it is. Applied in this order: straightened around its center,
/// cropped, then turned.
/// </summary>
public sealed record PageGeometry
{
    /// <summary>Beyond that, a page is not askew: it was laid another way.</summary>
    public const double LargestSlant = 45;

    public static PageGeometry AsIs { get; } = new();

    /// <summary>Quarter turns, clockwise, from 0 to 3.</summary>
    public int Turns
    {
        get;
        init => field = value is >= 0 and <= 3 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>In degrees, clockwise.</summary>
    public double Slant
    {
        get;
        init => field = Math.Abs(value) <= LargestSlant ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Null for the whole page.</summary>
    public CropBox? Crop { get; init; }

    public PageGeometry Turned(int quarterTurns) => this with { Turns = (Turns + quarterTurns % 4 + 4) % 4 };
}
