namespace PrinterApp.Imaging.Ink;

/// <summary>
/// Estimates the ink or toner a picture takes, to compare two versions of a page. It knows nothing of the
/// printer: neither its own mixes, nor what it spends on cleaning.
/// </summary>
public static class InkMeter
{
    /// <summary>
    /// The share of paper to cover for each tone, by the Yule-Nielsen formula with the usual factor of 2 and a
    /// black that reflects 3 %: a middle gray takes more than half the ink of a black, because dots spread.
    /// </summary>
    private static readonly double[] Coverage = [.. Enumerable.Range(0, 256).Select(value =>
        Math.Min(1, (1 - Math.Sqrt(Reflectance(value / 255.0))) / (1 - Math.Sqrt(0.03))))];

    /// <returns>1 for a side fully covered with one ink. Up to 2 with pure colors, which take two.</returns>
    public static double Measure(PixelImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        double total = 0;
        for (var y = 0; y < image.Height; y++)
        {
            var line = image.Line(y);
            if (image.Format == PixelFormat.Gray8)
            {
                foreach (var value in line) total += Coverage[value];
                continue;
            }
            for (var i = 0; i < line.Length; i += 3)
            {
                var (cyan, magenta, yellow) = (Coverage[line[i]], Coverage[line[i + 1]], Coverage[line[i + 2]]);
                // What the three inks share is printed in black.
                total += cyan + magenta + yellow - 2 * Math.Min(cyan, Math.Min(magenta, yellow));
            }
        }
        return total / ((double)image.Width * image.Height);
    }

    private static double Reflectance(double value) => value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
}
