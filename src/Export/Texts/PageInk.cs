using PrinterApp.Imaging;

namespace PrinterApp.Export.Texts;

/// <summary>The ink inside a rectangle of a picture, from 0 for the paper to 1 for the ink itself, whatever the colors of both.</summary>
internal sealed class PageInk
{
    /// <summary>Between the paper and the ink, out of 255. Less is a stain, or the back of the sheet.</summary>
    private const int LeastContrast = 60;

    /// <summary>The part of the pixels that may be darker than the ink: dust, and the noise of the scan.</summary>
    private const double Outliers = 0.02;

    private readonly float[] _ink;

    private PageInk(int width, int height, float[] ink) => (Width, Height, _ink) = (width, height, ink);

    public int Width { get; }

    public int Height { get; }

    public float this[int x, int y] => _ink[y * Width + x];

    /// <summary>In pixels. What goes out of the picture is left out.</summary>
    /// <returns>Null when nothing is written there.</returns>
    public static PageInk? In(PixelImage picture, double left, double top, double right, double bottom, double outliers = Outliers)
    {
        var (x0, y0) = (Math.Max(0, (int)Math.Floor(left)), Math.Max(0, (int)Math.Floor(top)));
        var (width, height) = (Math.Min(picture.Width, (int)Math.Ceiling(right)) - x0, Math.Min(picture.Height, (int)Math.Ceiling(bottom)) - y0);
        if (width <= 0 || height <= 0) return null;

        var grays = new int[width * height];
        var counts = new int[256];
        for (var y = 0; y < height; y++)
        {
            var line = picture.Line(y0 + y);
            for (var x = 0; x < width; x++)
            {
                var at = (x0 + x) * picture.BytesPerPixel;
                var gray = picture.Format == PixelFormat.Gray8 ? line[at] : (line[at] * 299 + line[at + 1] * 587 + line[at + 2] * 114) / 1000;
                grays[y * width + x] = gray;
                counts[gray]++;
            }
        }
        // Paper takes more room than letters.
        var paper = Rank(counts, grays.Length / 2);
        var aside = (int)(grays.Length * outliers);
        var (darkest, lightest) = (Rank(counts, aside), Rank(counts, grays.Length - 1 - aside));
        var full = paper - darkest >= lightest - paper ? darkest - paper : lightest - paper;
        return Math.Abs(full) < LeastContrast ? null : new(width, height, Array.ConvertAll(grays, g => Math.Clamp((float)(g - paper) / full, 0, 1)));
    }

    private static int Rank(int[] counts, int rank)
    {
        var value = 0;
        for (var seen = counts[0]; seen <= rank && value < 255; seen += counts[value]) value++;
        return value;
    }
}
