using PrinterApp.Documents;
using PrinterApp.Export.Texts;
using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Sheets;

/// <summary>Chooses how many CSS pixels a page is wide: as on paper, 96 per inch, unless its letters say otherwise.</summary>
internal static class SheetScale
{
    private const int Narrowest = 200, Widest = 1200;

    /// <summary>Below that size, letters are those of a screen or of a photo, whose size on paper means nothing.</summary>
    private const double SmallestText = 9, UsualText = 15;

    /// <summary>In CSS pixels: a receipt of several meters is made smaller.</summary>
    private const double MaximumArea = 4_000_000;

    public static (int Width, int Height) Choose(PageSize size, PixelImage picture, IReadOnlyList<PageWord> words)
    {
        var shape = (double)picture.Height / picture.Width;
        var width = Math.Clamp(size.Width * 96 / 72, Narrowest, Widest);
        if (words.Count > 0)
        {
            var text = Figures.Median(words.Select(w => LetterSize.Of(w.Text, Math.Abs(w.Start.Y - w.Top.Y) * shape * width).Size));
            if (text is > 0.5 and < SmallestText) width = Math.Min(Widest, width * UsualText / text);
        }
        width = Math.Min(width, Math.Sqrt(MaximumArea / shape));
        var whole = Math.Max(1, (int)Math.Round(width));
        return (whole, Math.Max(1, (int)Math.Round(whole * shape)));
    }
}
