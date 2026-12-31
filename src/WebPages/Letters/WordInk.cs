using System.Runtime.InteropServices;
using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Letters;

/// <summary>What the picture shows of a word.</summary>
/// <param name="Box">Close to its ink, in CSS pixels.</param>
internal sealed record WordInk(Box Box, Shade Color, Shade Behind, Thumbnail Drawing)
{
    /// <summary>Between a word and what is behind it. Less is the back of the sheet, seen through the paper.</summary>
    private const int LeastContrast = 45;

    /// <summary>In pixels of the picture. Less is dust.</summary>
    private const int LeastPiece = 7;

    /// <summary>The empty columns between its letters, for a height of one. The widest first.</summary>
    public IReadOnlyList<double> Gaps { get; private init; } = [];

    /// <param name="box">In CSS pixels.</param>
    /// <param name="isCrossed">Whether something else is drawn over it: what goes out of the box would make the letters look larger.</param>
    /// <returns>Null when nothing can be seen there.</returns>
    public static WordInk? Read(PixelImage picture, Box box, double scale, bool isCrossed)
    {
        var (across, down) = isCrossed ? (0, 0) : (2, 3);
        if (picture.PlaceOf(Box.Between(box.X - across, box.Y - down, box.Right + across, box.Bottom + down), scale) is not { } place) return null;
        var part = picture.Cut(place);
        var pixels = part.Pixels.Span;
        var behind = FindBehind(part, scale);

        var contrasts = new int[place.Width * place.Height];
        var counts = new int[256];
        for (var i = 0; i < contrasts.Length; i++)
        {
            contrasts[i] = (int)behind.Apart(new(pixels[i * 3], pixels[i * 3 + 1], pixels[i * 3 + 2]));
            counts[contrasts[i]]++;
        }
        var full = Figures.Percentile(counts, 0.98);
        if (full < LeastContrast || FindEdges(contrasts, place.Width, place.Height, full) is not { } edges) return null;

        var ink = new float[edges.Width * edges.Height];
        for (var y = 0; y < edges.Height; y++)
            for (var x = 0; x < edges.Width; x++)
                ink[y * edges.Width + x] = Math.Min(1, (float)contrasts[(edges.Y + y) * place.Width + edges.X + x] / full);
        var strong = Figures.Percentile(counts, 0.95);
        List<Shade> shades = [];
        for (var i = 0; i < contrasts.Length; i++)
            if (contrasts[i] >= strong) shades.Add(new(pixels[i * 3], pixels[i * 3 + 1], pixels[i * 3 + 2]));

        var close = new Box((place.X + edges.X) / scale, (place.Y + edges.Y) / scale, edges.Width / scale, edges.Height / scale);
        return new(close, Shade.Median(shades), behind, new(ink, edges.Width, edges.Height)) { Gaps = FindGaps(ink, edges.Width, edges.Height) };
    }

    private static double[] FindGaps(float[] ink, int width, int height)
    {
        List<double> gaps = [];
        var start = 0;
        for (var x = 0; x < width; x++)
        {
            var isEmpty = true;
            for (var y = 0; y < height && isEmpty; y++) isEmpty = ink[y * width + x] <= 0.45f;
            if (isEmpty) continue;
            if (x > start) gaps.Add((x - start) / (double)height);
            start = x + 1;
        }
        return [.. gaps.OrderDescending()];
    }

    /// <summary>From around the word: large letters cover more of their box than what is behind them.</summary>
    private static Shade FindBehind(PixelImage part, double scale)
    {
        var (across, down) = (Math.Min((int)Math.Ceiling(2 * scale), (part.Width + 1) / 2), Math.Min((int)Math.Ceiling(3 * scale), (part.Height + 1) / 2));
        List<byte> around = [];
        for (var y = 0; y < part.Height; y++)
        {
            var line = part.Line(y);
            if (y < down || y >= part.Height - down) around.AddRange(line[..(part.Width * 3)]);
            else around.AddRange([.. line[..(across * 3)], .. line.Slice((part.Width - across) * 3, across * 3)]);
        }
        return MainShade.Of(CollectionsMarshal.AsSpan(around), 16);
    }

    private static PixelRectangle? FindEdges(int[] contrasts, int width, int height, int full)
    {
        var ink = new Bits(width, height);
        for (var i = 0; i < contrasts.Length; i++) ink[i % width, i / width] = contrasts[i] > 0.45 * full;
        var pieces = new Blobs(ink).All.Where(b => b.Count >= LeastPiece).ToArray();
        if (pieces.Length == 0) return null;
        var (left, top) = (pieces.Min(p => p.X), pieces.Min(p => p.Y));
        return new(left, top, pieces.Max(p => p.X + p.Width) - left, pieces.Max(p => p.Y + p.Height) - top);
    }
}
