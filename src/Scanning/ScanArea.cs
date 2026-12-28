namespace PrinterApp.Scanning;

/// <summary>What to scan, from the top left corner. In 300ths of an inch, the unit of eSCL.</summary>
public sealed record ScanArea(int Left, int Top, int Width, int Height)
{
    public static ScanArea A4 { get; } = new(0, 0, 2480, 3508);

    public static ScanArea Letter { get; } = new(0, 0, 2550, 3300);

    /// <summary>The part that fits in the given size; at least one unit is left.</summary>
    internal ScanArea Within(int width, int height)
    {
        int left = Math.Clamp(Left, 0, width - 1), top = Math.Clamp(Top, 0, height - 1);
        return new(left, top, Math.Clamp(Width, 1, width - left), Math.Clamp(Height, 1, height - top));
    }
}
