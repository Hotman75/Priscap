using PrinterApp.Imaging;

namespace PrinterApp.Editing.Inspection;

/// <summary>
/// Tells a photo laid on the glass from anything else, and where it ends. What it leaves out is lost to the eye: at the
/// least doubt, nothing is found.
/// </summary>
internal static class PictureFinder
{
    /// <summary>The lid of a scanner is white. A light wall or a sky may fill a photo as evenly, but darker.</summary>
    private const int DarkestLid = 225;

    /// <summary>A photo has light parts; a page of text covers far less.</summary>
    private const double Cover = 0.6;

    /// <summary>In points: smaller is a stamp, a logo or a thick line.</summary>
    private const double SmallestSide = 72;

    private const double LongestShape = 5;

    /// <summary>
    /// A photo pushed into a corner of the glass touches two sides of the page. With three, it fills the page, and what
    /// looks like the lid is its sky.
    /// </summary>
    private const int MostSides = 2;

    /// <summary>Out of 256. A box filled with one color has most of its ink that close to it.</summary>
    private const int FlatSpread = 8;

    private const double FlatShare = 0.5;

    /// <summary>In pixels. The mean of a block shows a light sky or a pale border that noise hides in a pixel.</summary>
    private const int Block = 4;

    /// <summary>Out of 256, darker than the lid.</summary>
    private const int Pale = 6;

    /// <summary>In blocks: fewer together are dust.</summary>
    private const int FewestBlocks = 4;

    /// <param name="scale">In pixels per point.</param>
    /// <param name="edge">In pixels: the shadows of the edges.</param>
    /// <returns>The whole picture, with its lightest parts. Null when there is none.</returns>
    public static PixelRectangle? Find(PixelImage gray, InkMap map, double scale, int edge)
    {
        if (map.Paper < DarkestLid || map.FindBounds() is not { } dark) return null;
        var (shortest, longest) = (Math.Min(dark.Width, dark.Height), Math.Max(dark.Width, dark.Height));
        if (shortest < SmallestSide * scale || longest > LongestShape * shortest) return null;
        if (CountSides(map, dark, edge) > MostSides || map.Cover(dark) < Cover || IsFlat(gray, map, dark)) return null;
        return FindPale(gray, map.Paper, edge) is { } pale ? Join(dark, pale) : dark;
    }

    private static int CountSides(InkMap map, PixelRectangle box, int edge) =>
        (box.X <= edge ? 1 : 0) + (box.Y <= edge ? 1 : 0)
        + (box.X + box.Width >= map.Width - edge ? 1 : 0) + (box.Y + box.Height >= map.Height - edge ? 1 : 0);

    private static bool IsFlat(PixelImage gray, InkMap map, PixelRectangle box)
    {
        var levels = new int[256];
        var ink = 0;
        for (var y = box.Y; y < box.Y + box.Height; y++)
        {
            var line = gray.Line(y);
            var marks = map.Line(y);
            for (var x = box.X; x < box.X + box.Width; x++)
            {
                if (!marks[x]) continue;
                levels[line[x]]++;
                ink++;
            }
        }
        var usual = Array.IndexOf(levels, levels.Max());
        var near = 0;
        for (var level = Math.Max(0, usual - FlatSpread); level <= Math.Min(255, usual + FlatSpread); level++) near += levels[level];
        return near > FlatShare * ink;
    }

    private static PixelRectangle? FindPale(PixelImage gray, int paper, int edge)
    {
        var (width, height) = (gray.Width / Block, gray.Height / Block);
        var marks = new bool[width * height];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var (left, top) = (x * Block, y * Block);
                if (left < edge || top < edge || left + Block > gray.Width - edge || top + Block > gray.Height - edge) continue;
                var sum = 0;
                for (var line = top; line < top + Block; line++)
                    foreach (var level in gray.Line(line).Slice(left, Block)) sum += level;
                marks[y * width + x] = sum < (paper - Pale) * Block * Block;
            }
        var pale = new InkMap(width, height, marks, paper);
        pale.Clean(FewestBlocks, 0, int.MaxValue);
        return pale.FindBounds() is { } found ? new(found.X * Block, found.Y * Block, found.Width * Block, found.Height * Block) : null;
    }

    private static PixelRectangle Join(PixelRectangle a, PixelRectangle b)
    {
        var (left, top) = (Math.Min(a.X, b.X), Math.Min(a.Y, b.Y));
        return new(left, top, Math.Max(a.X + a.Width, b.X + b.Width) - left, Math.Max(a.Y + a.Height, b.Y + b.Height) - top);
    }
}
