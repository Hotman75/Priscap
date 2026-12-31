namespace PrinterApp.WebPages.Pixels;

/// <summary>Finds the color that most pixels have, but for the noise of the scan.</summary>
internal static class MainShade
{
    /// <param name="pixels">Three bytes each, at least one pixel.</param>
    /// <param name="step">Two colors are taken as one when each of their parts falls within the same step, or the next one.</param>
    public static Shade Of(ReadOnlySpan<byte> pixels, int step)
    {
        var levels = 255 / step + 1;
        var counts = new int[levels * levels * levels];
        for (var i = 0; i < pixels.Length; i += 3) counts[(pixels[i] / step * levels + pixels[i + 1] / step) * levels + pixels[i + 2] / step]++;
        var most = Array.IndexOf(counts, counts.Max());
        var (red, green, blue) = (most / levels / levels, most / levels % levels, most % levels);

        var (reds, greens, blues) = (new int[256], new int[256], new int[256]);
        for (var i = 0; i < pixels.Length; i += 3)
        {
            if (Math.Abs(pixels[i] / step - red) > 1 || Math.Abs(pixels[i + 1] / step - green) > 1 || Math.Abs(pixels[i + 2] / step - blue) > 1) continue;
            reds[pixels[i]]++;
            greens[pixels[i + 1]]++;
            blues[pixels[i + 2]]++;
        }
        return new(Figures.Percentile(reds, 0.5), Figures.Percentile(greens, 0.5), Figures.Percentile(blues, 0.5));
    }
}
