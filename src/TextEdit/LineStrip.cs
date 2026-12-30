using PrinterApp.Imaging;

namespace PrinterApp.TextEdit;

/// <summary>
/// The band of a page that holds a line of text, each column moved up or down by whole pixels so that the line is level.
/// Nothing is resampled: what is not written again keeps the pixels of the page.
/// </summary>
internal sealed class LineStrip
{
    private const int PaperStep = 16;

    private readonly PixelImage _page;
    private readonly double _lean;
    private readonly double _origin;
    private readonly float[] _paper;

    /// <param name="top">At <paramref name="origin"/>, in pixels of the page.</param>
    public LineStrip(PixelImage page, double lean, double origin, int top, int height)
    {
        (_page, _lean, _origin, Top, Height) = (page, lean, origin, top, height);
        _paper = FindPaper();
    }

    public int Width => _page.Width;

    public int Height { get; }

    public int Top { get; }

    /// <summary>The row of the page, for a row of the strip.</summary>
    public int RowOf(int x, int y) => Top + y + (int)Math.Round(_lean * (x - _origin));

    /// <summary>Beyond the page, it is paper.</summary>
    public (float R, float G, float B) At(int x, int y)
    {
        var row = RowOf(x, y);
        if (x < 0 || x >= Width || row < 0 || row >= _page.Height) return PaperAt(x);
        var line = _page.Line(row);
        return _page.Format == PixelFormat.Gray8 ? (line[x], line[x], line[x]) : (line[3 * x], line[3 * x + 1], line[3 * x + 2]);
    }

    public (float R, float G, float B) PaperAt(int x)
    {
        x = Math.Clamp(x, 0, Width - 1);
        return (_paper[3 * x], _paper[3 * x + 1], _paper[3 * x + 2]);
    }

    /// <summary>
    /// Letters cover less than half of a line: the median is the paper, be it white or dark. It is taken around each column,
    /// as a page is darker near its fold.
    /// </summary>
    private float[] FindPaper()
    {
        var reach = Math.Max(Height, 24);
        var count = (Width - 1) / PaperStep + 2;
        var knots = new float[3 * count];
        var levels = new int[3][] { new int[256], new int[256], new int[256] };
        var gray = _page.Format == PixelFormat.Gray8;
        for (var knot = 0; knot < count; knot++)
        {
            foreach (var channel in levels) Array.Clear(channel);
            var total = 0;
            var (from, to) = (Math.Clamp(knot * PaperStep - reach, 0, Width - 1), Math.Min(Width, knot * PaperStep + reach));
            for (var x = from; x < to; x += 2)
            {
                for (var y = 0; y < Height; y++)
                {
                    var row = RowOf(x, y);
                    if (row < 0 || row >= _page.Height) continue;
                    var line = _page.Line(row);
                    total++;
                    for (var c = 0; c < 3; c++) levels[c][gray ? line[x] : line[3 * x + c]]++;
                }
            }
            for (var c = 0; c < 3; c++) knots[3 * knot + c] = Median(levels[c], total);
        }
        var paper = new float[3 * Width];
        for (var x = 0; x < Width; x++)
        {
            var (knot, part) = (x / PaperStep, x % PaperStep / (float)PaperStep);
            for (var c = 0; c < 3; c++) paper[3 * x + c] = knots[3 * knot + c] * (1 - part) + knots[3 * (knot + 1) + c] * part;
        }
        return paper;
    }

    private static float Median(int[] levels, int total)
    {
        var seen = 0;
        for (var level = 0; level < 256; level++) if ((seen += levels[level]) * 2 >= total && total > 0) return level;
        return 255;
    }
}
