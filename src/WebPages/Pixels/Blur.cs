namespace PrinterApp.WebPages.Pixels;

/// <summary>Spreads the edges of a drawing, as a scanner does.</summary>
internal static class Blur
{
    /// <summary>The part of the pixels that may be lighter than the full ink.</summary>
    private const double Lightest = 0.98;

    /// <summary>Then its darkest parts are made full again, as those of a word seen on a page.</summary>
    /// <param name="drawing">From 0 to 1.</param>
    /// <param name="reach">In pixels, about two thirds of the pixels stay within it.</param>
    public static void Apply(float[] drawing, int width, int height, int reach)
    {
        // Twice an even one is close to a real one.
        var side = Math.Max(1, (int)Math.Round((Math.Sqrt(6 * reach * reach + 1) - 1) / 2));
        for (var time = 0; time < 2; time++)
        {
            for (var y = 0; y < height; y++) Slide(drawing, y * width, 1, width, side);
            for (var x = 0; x < width; x++) Slide(drawing, x, width, height, side);
        }
        var counts = new int[256];
        foreach (var value in drawing) counts[(int)(Math.Min(1, value) * 255)]++;
        var full = Math.Max(0.05f, Figures.Percentile(counts, Lightest) / 255f);
        for (var i = 0; i < drawing.Length; i++) drawing[i] = Math.Min(1, drawing[i] / full);
    }

    private static void Slide(float[] values, int start, int step, int count, int side)
    {
        var line = new float[count];
        for (var i = 0; i < count; i++) line[i] = values[start + i * step];
        var sum = 0f;
        for (var i = 0; i < Math.Min(side, count); i++) sum += line[i];
        for (var i = 0; i < count; i++)
        {
            if (i + side < count) sum += line[i + side];
            if (i - side - 1 >= 0) sum -= line[i - side - 1];
            values[start + i * step] = sum / (2 * side + 1);
        }
    }
}
