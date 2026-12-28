namespace PrinterApp.Layout;

/// <summary>In points, on the sheet as it is fed.</summary>
public readonly record struct Margins(double Left, double Top, double Right, double Bottom)
{
    public static Margins None => default;

    public static Margins Same(double margin) => new(margin, margin, margin, margin);

    /// <summary>On each side, the larger of the two.</summary>
    public static Margins Largest(Margins a, Margins b) =>
        new(Math.Max(a.Left, b.Left), Math.Max(a.Top, b.Top), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom));

    internal bool IsValid => IsLength(Left) && IsLength(Top) && IsLength(Right) && IsLength(Bottom);

    private static bool IsLength(double value) => double.IsFinite(value) && value >= 0;
}
