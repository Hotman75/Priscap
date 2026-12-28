using PrinterApp.Imaging;

namespace PrinterApp.Editing.Inspection;

/// <summary>Where a page is not bare paper.</summary>
internal sealed class InkMap
{
    /// <summary>Out of 256. What shows through from the other side of a sheet is fainter; a light pencil is darker.</summary>
    private const int Contrast = 32;

    /// <summary>Darker than that, what is the most common is not paper.</summary>
    private const int DarkestPaper = 160;

    private const int PaperSpread = 12;

    /// <summary>With less paper than that, a picture fills the page: nothing can be told from the rest.</summary>
    private const double LeastPaper = 0.15;

    private readonly bool[] _ink, _large;

    public InkMap(int width, int height, bool[] ink, int paper) => (Width, Height, _ink, _large, Paper) = (width, height, ink, new bool[ink.Length], paper);

    public int Width { get; }
    public int Height { get; }

    /// <summary>The level of bare paper, out of 256.</summary>
    public int Paper { get; }

    public ReadOnlySpan<bool> Line(int y) => _ink.AsSpan(y * Width, Width);

    /// <summary>What belongs to something larger than a letter. Known once cleaned.</summary>
    public bool IsLarge(int x, int y) => _large[y * Width + x];

    /// <returns>Null when no paper can be seen.</returns>
    public static InkMap? Of(PixelImage gray)
    {
        var pixels = gray.Pixels.Span;
        var levels = new int[256];
        foreach (var level in pixels) levels[level]++;
        var paper = DarkestPaper;
        for (var level = DarkestPaper; level < levels.Length; level++) if (levels[level] >= levels[paper]) paper = level;
        var near = 0L;
        for (var level = paper - PaperSpread; level <= Math.Min(255, paper + PaperSpread); level++) near += levels[level];
        if (near < LeastPaper * pixels.Length) return null;

        var ink = new bool[pixels.Length];
        for (var i = 0; i < ink.Length; i++) ink[i] = pixels[i] < paper - Contrast;
        return new(gray.Width, gray.Height, ink, paper);
    }

    /// <summary>Takes away what a scanner adds by itself: specks of dust, and the shadows along the edges of the page.</summary>
    /// <param name="speck">In pixels: what covers fewer of them goes away.</param>
    /// <param name="edge">In pixels: a shadow touches an edge, runs along it, and stays that close to it.</param>
    /// <param name="large">In pixels: what is longer is no letter.</param>
    public void Clean(int speck, int edge, int large)
    {
        var seen = new bool[_ink.Length];
        var spot = new List<int>();
        for (var start = 0; start < _ink.Length; start++)
        {
            if (!_ink[start] || seen[start]) continue;
            spot.Clear();
            spot.Add(start);
            seen[start] = true;
            var (left, top, right, bottom) = (Width, Height, 0, 0);
            // Shadows of two edges meet in a corner: each pixel counts, not only the box around them.
            var isAlongEdges = true;
            for (var i = 0; i < spot.Count; i++)
            {
                var (x, y) = (spot[i] % Width, spot[i] / Width);
                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
                isAlongEdges &= x < edge || y < edge || x >= Width - edge || y >= Height - edge;
                for (var ny = Math.Max(0, y - 1); ny <= Math.Min(Height - 1, y + 1); ny++)
                    for (var nx = Math.Max(0, x - 1); nx <= Math.Min(Width - 1, x + 1); nx++)
                    {
                        var next = ny * Width + nx;
                        if (!_ink[next] || seen[next]) continue;
                        seen[next] = true;
                        spot.Add(next);
                    }
            }
            var isLarge = Math.Max(right - left, bottom - top) >= large;
            var touches = left <= 1 || top <= 1 || right >= Width - 2 || bottom >= Height - 2;
            // A line of text at the very foot of a page is made of short pieces.
            if (spot.Count < speck || isAlongEdges && touches && isLarge) foreach (var i in spot) _ink[i] = false;
            else if (isLarge) foreach (var i in spot) _large[i] = true;
        }
    }

    /// <summary>The smallest box that holds all of the ink. Null when there is none.</summary>
    public PixelRectangle? FindBounds()
    {
        var (left, top, right, bottom) = (Width, Height, -1, -1);
        for (var y = 0; y < Height; y++)
        {
            var line = Line(y);
            var first = line.IndexOf(true);
            if (first < 0) continue;
            (left, right) = (Math.Min(left, first), Math.Max(right, line.LastIndexOf(true)));
            if (top == Height) top = y;
            bottom = y;
        }
        return right < 0 ? null : new(left, top, right - left + 1, bottom - top + 1);
    }

    /// <summary>How much of a box is ink, from 0 to 1.</summary>
    public double Cover(PixelRectangle box)
    {
        var ink = 0L;
        for (var y = box.Y; y < box.Y + box.Height; y++) ink += Line(y).Slice(box.X, box.Width).Count(true);
        return (double)ink / ((long)box.Width * box.Height);
    }
}
