namespace PrinterApp.WebPages.Pixels;

internal static class Figures
{
    /// <param name="values">At least one.</param>
    public static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2;
    }

    /// <param name="counts">How many times each value is there.</param>
    /// <param name="part">From 0 to 1.</param>
    public static int Percentile(ReadOnlySpan<int> counts, double part)
    {
        var total = 0;
        foreach (var count in counts) total += count;
        var rank = (int)(part * Math.Max(0, total - 1));
        var value = 0;
        for (var seen = counts[0]; seen <= rank && value < counts.Length - 1; seen += counts[value]) value++;
        return value;
    }
}
