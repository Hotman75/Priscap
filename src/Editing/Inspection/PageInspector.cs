using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Editing.Pages;
using PrinterApp.Imaging;

namespace PrinterApp.Editing.Inspection;

/// <summary>Looks at a scanned page to propose how to tidy it. Changes nothing.</summary>
public static class PageInspector
{
    /// <summary>In pixels per inch: enough to tell lines of small text apart.</summary>
    private const double Resolution = 100;

    /// <summary>An A3 page has 2 million pixels. A larger one is looked at less finely.</summary>
    private const double MaximumPixels = 4_000_000;

    /// <summary>In degrees. Less cannot be seen, and straightening costs a page its original pixels.</summary>
    private const double SmallestSlant = 0.3;

    /// <summary>In square points: a grain of dust, or a lone full stop.</summary>
    private const double SpeckArea = 3;

    /// <summary>In points: the shadow of a sheet or of the lid.</summary>
    private const double EdgeShadow = 9;

    /// <summary>In points, left around text. A picture is cut at its edge.</summary>
    private const double Margin = 14;

    /// <summary>In points: what is longer is no letter of a text.</summary>
    private const double LargestLetter = 72;

    /// <summary>Of what is on the page: dust may leave it once straightened, but nothing else.</summary>
    private const double MostLost = 0.001;

    /// <summary>With less than that to take away on both sides, a page is whole.</summary>
    private const double WholePage = 0.95;

    /// <param name="mayBeStuck">The sheet moved while it was read. On the glass, it does not.</param>
    /// <exception cref="DocumentException">The page cannot be drawn.</exception>
    public static PageFindings Inspect(IOpenDocument document, int page, bool mayBeStuck, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        var look = Look(document, page, 0, cancellation);
        if (look.Map is not { } map) return PageFindings.None;
        // Its stripes would pass for a picture to cut out.
        if (mayBeStuck && (StuckSheet.IsSeen(look.Gray, map) || StillGrain.IsSeen(look.Gray, map, look.Edge))) return PageFindings.None with { IsStuck = true };
        if (map.FindBounds() is null) return PageFindings.None with { IsBlank = true };

        var slant = SlantFinder.Find(map, cancellation) is { } lean && Math.Abs(lean) >= SmallestSlant ? -lean : 0;
        if (slant != 0)
        {
            // What was laid in a corner of the glass would leave the page: it stays askew, but whole.
            if (LosesInk(map, PlacementOf(document, page, slant), look.Scale)) return PageFindings.None;
            look = Look(document, page, slant, cancellation);
        }
        if (look.Map?.FindBounds() is not { } bounds) return PageFindings.None with { Slant = slant };
        if (PictureFinder.Find(look.Gray, look.Map, look.Scale, look.Edge) is { } picture && FindContent(look.Map, picture, 0) is { } cut)
            return new(slant, cut, true, false);
        return new(slant, FindContent(look.Map, bounds, Margin * look.Scale), false, false);
    }

    /// <param name="Scale">In pixels per point.</param>
    /// <param name="Edge">In pixels: how far shadows reach.</param>
    private readonly record struct Sight(PixelImage Gray, InkMap? Map, double Scale, int Edge);

    private static PagePlacement PlacementOf(IOpenDocument document, int page, double slant) =>
        PagePlacement.Of(document.GetPageSize(page), PageGeometry.AsIs with { Slant = slant });

    private static Sight Look(IOpenDocument document, int page, double slant, CancellationToken cancellation)
    {
        var size = document.GetPageSize(page);
        var scale = Math.Min(Resolution / 72, Math.Sqrt(MaximumPixels / (size.Width * size.Height)));
        var (width, height) = (Math.Max(1, (int)Math.Round(size.Width * scale)), Math.Max(1, (int)Math.Round(size.Height * scale)));
        var image = PixelImage.Create(width, height, PixelFormat.Gray8);
        image.Pixels.Span.Fill(byte.MaxValue);
        var toTarget = PlacementOf(document, page, slant).FromSource * Matrix3x2.CreateScale((float)(width / size.Width), (float)(height / size.Height));
        document.DrawPage(page, image, toTarget, new(0, 0, width, height), cancellation);
        cancellation.ThrowIfCancellationRequested();
        var map = InkMap.Of(image);
        // On a narrow strip, the edges must not take everything.
        var edge = Math.Min((int)(EdgeShadow * scale), Math.Min(width, height) / 20);
        map?.Clean(Math.Max(1, (int)(SpeckArea * scale * scale)), edge, (int)(LargestLetter * scale));
        return new(image, map, scale, edge);
    }

    private static bool LosesInk(InkMap map, PagePlacement placement, double scale)
    {
        var (all, lost) = (0L, 0L);
        for (var y = 0; y < map.Height; y++)
        {
            var line = map.Line(y);
            for (var x = 0; x < line.Length; x++)
            {
                if (!line[x]) continue;
                all++;
                var at = Vector2.Transform(new((float)((x + 0.5) / scale), (float)((y + 0.5) / scale)), placement.FromSource);
                if (at.X < 0 || at.Y < 0 || at.X > placement.Size.Width || at.Y > placement.Size.Height) lost++;
            }
        }
        return lost > MostLost * all;
    }

    private static CropBox? FindContent(InkMap map, PixelRectangle bounds, double margin)
    {
        var (left, top) = (Math.Max(0, bounds.X - margin) / map.Width, Math.Max(0, bounds.Y - margin) / map.Height);
        var right = Math.Min(map.Width, bounds.X + bounds.Width + margin) / map.Width;
        var bottom = Math.Min(map.Height, bounds.Y + bounds.Height + margin) / map.Height;
        if (right - left >= WholePage && bottom - top >= WholePage) return null;
        return right - left < CropBox.Smallest || bottom - top < CropBox.Smallest ? null : new(left, top, right - left, bottom - top);
    }
}
