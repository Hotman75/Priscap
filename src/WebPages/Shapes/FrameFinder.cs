using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Shapes;

/// <summary>Finds what thin lines draw: frames, boxes to tick, tables, and lines alone.</summary>
internal sealed class FrameFinder(Sheet sheet, SheetViews views, CancellationToken cancellation)
{
    /// <summary>In fine pixels, from the edge of a frame: where its line is looked for.</summary>
    private const int Edge = 9;

    /// <summary>In fine pixels. More is not a line.</summary>
    private const int Thickest = 12;

    /// <summary>In fine pixels, for the side of a box to tick.</summary>
    private const int LargestTick = 60;

    /// <summary>In fine pixels. A shorter upright line is a letter, or the sign between two links.</summary>
    private const int ShortestUpright = 64;

    /// <summary>In CSS pixels, around a photo: its edge is not a line.</summary>
    private const double Around = 3;

    /// <param name="contrast">Between a line and what is behind it.</param>
    /// <param name="photos">What touches one of them is also looked for without it.</param>
    public List<Shape> Find(double contrast, IReadOnlyList<Box> photos)
    {
        var ink = views.FindInk(contrast, cancellation);
        var blobs = new Blobs(ink.Thicken());
        List<Shape> found = [.. blobs.All.Select(b => Describe(blobs, b)).OfType<Shape>()];
        if (photos.Count == 0) return found;

        foreach (var photo in photos) ShapeEraser.Clear(ink, photo, Around);
        blobs = new(ink.Thicken());
        var cut = blobs.All.Where(b => photos.Any(p => p.Touches(b.Box.Halved(), Around + 1))).Select(b => Describe(blobs, b)).OfType<Rule>();
        return [.. found, .. cut.Where(r => !found.OfType<Rule>().Any(f => f.Box.Holds(r.Box)))];
    }

    private Shape? Describe(Blobs blobs, Blob blob)
    {
        if ((blob is { Height: < 14, Width: > 120 } || IsUprightLine(blob)) && blob.Count > 0.6 * blob.Width * blob.Height)
        {
            var thickness = Math.Max(1, Math.Round(Math.Min(blob.Width, blob.Height) / 2.0 - 1));
            return new Rule(new(blob.X / 2.0, blob.Y / 2.0, blob.Width / 2.0, blob.Height / 2.0), Shade.MedianOfDarkest(Pixels(blobs, blob), 2), thickness);
        }
        if (blob.Width < 24 || blob.Height < 24) return null;

        var (rows, columns) = Measure(blobs, blob, 0);
        var (level, upright) = (Math.Min(rows[..Edge].Max(), rows[^Edge..].Max()), Math.Min(columns[..Edge].Max(), columns[^Edge..].Max()));
        // Round corners leave the upright sides incomplete.
        if (level < 0.6 || upright < 0.35) return null;
        if (blob is { Width: < LargestTick, Height: < LargestTick })
        {
            if (Math.Abs(blob.Width - blob.Height) > 8 || upright < 0.6 || !IsEmpty(blobs, blob)) return null;
        }
        else if (blob.Height < 36) return null;

        var box = new Box((blob.X + 1) / 2.0, (blob.Y + 1) / 2.0, blob.Width / 2.0 - 1, blob.Height / 2.0 - 1);
        var across = Lines(rows);
        // The color of a heading hides the upright lines that cross it.
        var down = Lines(across.Count >= 3 ? Measure(blobs, blob, (int)across[1]).Columns : columns);
        if (across.Count >= 3 && down.Count >= 2 || down.Count >= 3 && across.Count >= 2)
            return new Grid(box, GridShade(blob, across), [.. down.Select(x => (blob.X + x) / 2)], [.. across.Select(y => (blob.Y + y) / 2)], []);

        var shade = Shade.MedianOfDarkest(Pixels(blobs, blob), 3);
        return new Frame(box, shade, Thickness(blobs, blob), CornerRadius.Measure(sheet.Picture, sheet.Scale, box, s => s.Apart(shade) < 70));
    }

    /// <summary>Not the edge of the sheet, that a scan often shows.</summary>
    private bool IsUprightLine(Blob blob) =>
        blob is { Width: < 14, Height: > ShortestUpright } && blob.X > views.Fine.Width / 50 && blob.X + blob.Width < views.Fine.Width - views.Fine.Width / 50;

    /// <param name="top">In the blob: what is above is left out.</param>
    /// <returns>The part of each row, and of each column, that the blob covers.</returns>
    private static (double[] Rows, double[] Columns) Measure(Blobs blobs, Blob blob, int top)
    {
        var (rows, columns) = (new double[blob.Height], new double[blob.Width]);
        for (var y = top; y < blob.Height; y++)
        {
            for (var x = 0; x < blob.Width; x++)
            {
                if (!blobs.Has(blob, x, y)) continue;
                rows[y] += 1.0 / blob.Width;
                columns[x] += 1.0 / (blob.Height - top);
            }
        }
        return (rows, columns);
    }

    /// <summary>A letter such as O or D has something in the middle, or no straight side.</summary>
    private static bool IsEmpty(Blobs blobs, Blob blob)
    {
        var count = 0;
        for (var y = 6; y < blob.Height - 6; y++)
            for (var x = 6; x < blob.Width - 6; x++)
                if (blobs.Has(blob, x, y)) count++;
        return count <= 0.05 * (blob.Width - 12) * (blob.Height - 12);
    }

    /// <summary>The middle of each line that goes from side to side.</summary>
    private static List<double> Lines(double[] parts)
    {
        List<double> lines = [];
        for (var i = 0; i < parts.Length; i++)
        {
            var start = i;
            while (i < parts.Length && parts[i] > 0.8) i++;
            if (i > start && i - start < Thickest) lines.Add((start + i) / 2.0);
        }
        return lines;
    }

    private static double Thickness(Blobs blobs, Blob blob) =>
        Math.Max(1, (Enumerable.Range(0, Math.Min(blob.Height, Edge * 2)).Count(y => blobs.Has(blob, blob.Width / 2, y)) - 1) / 2.0);

    private List<Shade> Pixels(Blobs blobs, Blob blob)
    {
        List<Shade> pixels = [];
        for (var y = 0; y < blob.Height; y++)
            for (var x = 0; x < blob.Width; x++)
                if (blobs.Has(blob, x, y)) pixels.Add(views.Fine.At(blob.X + x, blob.Y + y));
        return pixels;
    }

    /// <summary>From the lines under the first one, which may be hidden by the color of a heading.</summary>
    private Shade GridShade(Blob blob, List<double> rows)
    {
        List<Shade> darkest = [];
        foreach (var row in rows.Skip(1))
        {
            var (first, last) = (Math.Max(0, (int)row - 2), Math.Min(blob.Height - 1, (int)row + 2));
            for (var x = 8; x < blob.Width - 8; x++)
                darkest.Add(Enumerable.Range(first, last - first + 1).Select(y => views.Fine.At(blob.X + x, blob.Y + y)).MinBy(s => s.Sum));
        }
        return Shade.Median(darkest);
    }
}
