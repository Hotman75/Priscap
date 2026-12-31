using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Sheets;

/// <summary>Makes the paper white and the ink full, as they are on a screen.</summary>
internal static class PaperWhitening
{
    /// <summary>What the paper becomes. A little noise stays under white.</summary>
    public const byte White = 253;

    /// <summary>Darker, it is a page of color, or a photo.</summary>
    private const double DarkestPaper = 150;

    /// <summary>A sheet with nothing dark on it has no ink to compare with.</summary>
    private const double LightestInk = 90;

    /// <summary>Between the parts of its color: a paper that has more of one than of another was chosen for its color.</summary>
    private const double LeastTint = 18;

    /// <summary>Between the parts of its color: with less, an ink is black, gray, or a dark brown.</summary>
    private const double ColoredInk = 40;

    /// <summary>Lighter, thin gray letters and the edges of colored ones look the same.</summary>
    private const double LightestBlack = 120;

    /// <summary>The darkest ink of a page is seldom a full black.</summary>
    private const double InkLevel = 0.75;

    /// <summary>What letters that are thin, or few, still cover of a page.</summary>
    private const double InkPart = 0.0005;

    /// <summary>The paper is the same nearly everywhere. The colors of a photo are not.</summary>
    private const double LeastPaper = 0.25;

    /// <summary>Between two points of the same paper.</summary>
    private const double PaperNoise = 12;

    /// <param name="hasWords">Without any, the page may be a photo from side to side: its colors are kept.</param>
    /// <returns>In Rgb24.</returns>
    public static PixelImage Apply(PixelImage picture, bool hasWords)
    {
        var (paper, ink, part) = Measure(picture);
        // One reference for the three parts leaves its color to the paper.
        var isTinted = paper.Highest - paper.Lowest >= LeastTint;
        var isPhoto = !hasWords && (isTinted || part < LeastPaper);
        if (isTinted) paper = new(paper.Highest, paper.Highest, paper.Highest);
        var levels = isPhoto || paper.Lowest < DarkestPaper ? null : new[] { Levels(paper.Red, ink), Levels(paper.Green, ink), Levels(paper.Blue, ink) };
        var white = PixelImage.Create(picture.Width, picture.Height, PixelFormat.Rgb24);
        var from = picture.Pixels.Span;
        var to = white.Pixels.Span;
        var isGray = picture.Format == PixelFormat.Gray8;
        for (var i = 0; i < to.Length; i++)
        {
            var value = from[isGray ? i / 3 : i];
            to[i] = levels is null ? value : levels[i % 3][value];
        }
        return white;
    }

    /// <summary>The paper is the usual color among the lighter half of the page.</summary>
    /// <returns>With the part of the page that has the color of the paper.</returns>
    private static (Shade Paper, double Ink, double Part) Measure(PixelImage picture)
    {
        List<Shade> shades = [];
        var step = Math.Max(1, picture.Width / 350);
        for (var y = 0; y < picture.Height; y += step)
        {
            var line = picture.Line(y);
            for (var x = 0; x < picture.Width; x += step)
                shades.Add(picture.Format == PixelFormat.Gray8 ? new(line[x], line[x], line[x]) : new(line[x * 3], line[x * 3 + 1], line[x * 3 + 2]));
        }
        shades.Sort((a, b) => a.Sum.CompareTo(b.Sum));
        var paper = Shade.Median(shades[(shades.Count * 45 / 100)..]);
        return (paper, FindInk(shades), (double)shades.Count(IsPaper) / shades.Count);

        bool IsPaper(Shade s) => Math.Abs(s.Red - paper.Red) <= PaperNoise && Math.Abs(s.Green - paper.Green) <= PaperNoise && Math.Abs(s.Blue - paper.Blue) <= PaperNoise;
    }

    /// <returns>What a full black became in the scan. 0 when nothing on the page tells it.</returns>
    private static double FindInk(List<Shade> shades)
    {
        // The darkest part of each color, so that a color never ends darker than it was.
        var darkest = Darkest(shades);
        var black = Darkest(shades.Where(s => s.Highest - s.Lowest < ColoredInk));
        // A page written in one color, without any black: its color is not a black that became lighter.
        if (black > LightestBlack && black - darkest > ColoredInk) return 0;
        return Math.Min(LightestInk, darkest * InkLevel);

        double Darkest(IEnumerable<Shade> some)
        {
            var values = some.Select(s => s.Lowest).Order().ToArray();
            return values.Length == 0 ? White : values[Math.Min(values.Length - 1, (int)(shades.Count * InkPart))];
        }
    }

    private static byte[] Levels(double paper, double ink) =>
        [.. Enumerable.Range(0, 256).Select(v => (byte)Math.Clamp((v - ink) * White / (paper - ink), 0, 255))];
}
