using PrinterApp.Imaging;
using SkiaSharp;

namespace PrinterApp.TextEdit.Tests.Tools;

internal static class Compare
{
    public static PixelImage Apply(this TextCorrection correction, PixelImage page)
    {
        var to = PixelImage.Create(page.Width, page.Height, page.Format);
        for (var y = 0; y < page.Height; y++) page.Line(y).CopyTo(to.Line(y));
        var size = page.Format == PixelFormat.Rgb24 ? 3 : 1;
        for (var y = 0; y < correction.Place.Height; y++) correction.Picture.Line(y).CopyTo(to.Line(correction.Place.Y + y)[(correction.Place.X * size)..]);
        return to;
    }

    /// <summary>What differs between two pages, against the ink of the second one: 0 for the same, about 2 for two unrelated texts.</summary>
    public static double Apart(PixelImage a, PixelImage b, int left = 0, int right = int.MaxValue)
    {
        double apart = 0, ink = 0;
        var paper = b.Line(2)[4];
        for (var y = 0; y < a.Height; y++)
        {
            var (first, second) = (a.Line(y).ToArray(), b.Line(y).ToArray());
            for (var x = left; x < Math.Min(a.Width, right); x++)
            {
                var (p, q) = (first[3 * x + 1], second[3 * x + 1]);
                apart += Math.Max(0, Math.Abs(p - q) - 10);
                ink += Math.Max(0, Math.Abs(paper - q) - 10);
            }
        }
        return apart / Math.Max(1, ink);
    }

    /// <summary>How light the ink is, half of it being lighter: the pixels that are nearer to it than to the paper.</summary>
    public static int Ink(PixelImage page, PixelRectangle place)
    {
        List<int> inked = [];
        for (var y = place.Y; y < place.Y + place.Height; y++)
            for (var x = place.X; x < place.X + place.Width; x++)
                if (page.Line(y)[3 * x + 1] is < 130 and var level) inked.Add(level);
        inked.Sort();
        return inked[inked.Count / 2];
    }

    /// <summary>To look at the result, when asked for: one above the other.</summary>
    public static void Show(string name, params PixelImage[] pages)
    {
        if (Environment.GetEnvironmentVariable("TEXT_EDIT_SHEETS") is not { Length: > 0 } folder) return;
        using var bitmap = new SKBitmap(new SKImageInfo(pages[0].Width, pages.Sum(p => p.Height), SKColorType.Rgba8888, SKAlphaType.Opaque));
        var row = 0;
        foreach (var page in pages)
            for (var y = 0; y < page.Height; y++, row++)
                for (var x = 0; x < page.Width; x++) bitmap.SetPixel(x, row, new(page.Line(y)[3 * x], page.Line(y)[3 * x + 1], page.Line(y)[3 * x + 2]));
        Directory.CreateDirectory(folder);
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        bitmap.Encode(file, SKEncodedImageFormat.Png, 90);
    }
}
