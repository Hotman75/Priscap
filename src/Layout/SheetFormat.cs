namespace PrinterApp.Layout;

/// <summary>A sheet as the printer takes it, in points.</summary>
/// <param name="Unprintable">What the printer cannot reach. None when it prints to the edges.</param>
public sealed record SheetFormat(double Width, double Height, Margins Unprintable)
{
    public const double PointsPerInch = 72;

    /// <summary>From the unit of IPP, the hundredth of a millimeter.</summary>
    public static SheetFormat FromHundredthsOfMillimeter(int width, int height, int left = 0, int top = 0, int right = 0, int bottom = 0) =>
        new(Points(width), Points(height), new(Points(left), Points(top), Points(right), Points(bottom)));

    /// <summary>
    /// The pixels of the whole sheet. A pixel that would hang over the edge is left out: 2480 by 3507 for A4 at 300 dpi.
    /// </summary>
    public (int Width, int Height) PixelsAt(double dotsPerInch)
    {
        return (Pixels(Width), Pixels(Height));

        // The conversion from hundredths of a millimeter may leave a whole number just below itself.
        int Pixels(double points) => Math.Max(1, (int)Math.Floor(points * dotsPerInch / PointsPerInch + 1e-6));
    }

    internal Area Printable(Margins margins)
    {
        var all = Margins.Largest(Unprintable, margins);
        return Area.FromEdges(all.Left, all.Top, Width - all.Right, Height - all.Bottom);
    }

    private static double Points(int hundredths) => hundredths * PointsPerInch / 2540;
}
