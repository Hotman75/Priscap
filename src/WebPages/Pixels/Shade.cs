namespace PrinterApp.WebPages.Pixels;

/// <summary>A color, each part from 0 to 255.</summary>
internal readonly record struct Shade(double Red, double Green, double Blue)
{
    public double Sum => Red + Green + Blue;

    public double Lowest => Math.Min(Red, Math.Min(Green, Blue));

    public double Highest => Math.Max(Red, Math.Max(Green, Blue));

    /// <summary>The largest difference among the three parts.</summary>
    public double Apart(Shade other) =>
        Math.Max(Math.Abs(Red - other.Red), Math.Max(Math.Abs(Green - other.Green), Math.Abs(Blue - other.Blue)));

    /// <summary>Of each part on its own.</summary>
    /// <param name="shades">At least one.</param>
    public static Shade Median(IReadOnlyCollection<Shade> shades) =>
        new(Figures.Median(shades.Select(s => s.Red)), Figures.Median(shades.Select(s => s.Green)), Figures.Median(shades.Select(s => s.Blue)));

    /// <summary>Of the darkest ones only: along a thin line, the others are mixed with the paper.</summary>
    /// <param name="shades">At least one. Sorted by this call.</param>
    public static Shade MedianOfDarkest(List<Shade> shades, int part)
    {
        shades.Sort((a, b) => a.Sum.CompareTo(b.Sum));
        return Median(shades[..Math.Max(1, shades.Count / part)]);
    }
}
