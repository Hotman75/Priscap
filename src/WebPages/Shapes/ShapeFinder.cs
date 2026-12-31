using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Shapes;

/// <summary>Finds all the shapes of a page, each of them once.</summary>
internal static class ShapeFinder
{
    /// <summary>In CSS pixels. A line as thick as that, along a side of an area, was drawn there.</summary>
    private const double Thick = 3;

    /// <summary>Between two parts of one line. More is a second line, drawn over the first one.</summary>
    private const double SameColor = 48, SameThickness = 1.6;

    /// <summary>A light gray line needs the second one, which also sees more of the noise.</summary>
    private const double Contrast = 34, LowContrast = 18;

    public static IReadOnlyList<Shape> Find(Sheet sheet, SheetViews views, CancellationToken cancellation)
    {
        var fills = WithoutLetters(new FillFinder(sheet, views.Colors, cancellation).Find(), sheet.Words);
        var all = WithInner(fills).ToArray();
        Box[] photos = [.. all.OfType<Photo>().Select(p => p.Box)];
        var finder = new FrameFinder(sheet, views, cancellation);
        var frames = finder.Find(Contrast, photos);
        frames.AddRange(finder.Find(LowContrast, photos).Where(f => !frames.Any(g => IsSame(f.Box, g.Box))));

        // Of a pale line, the first look may see a part only.
        frames.RemoveAll(f => f is Rule part && frames.Any(g => g is Rule whole && IsPartOf(part, whole)));

        // The edge of an area of color is often seen as a frame too.
        var others = WithoutLetters(frames, sheet.Words)
            .Where(f => f is not Frame || !all.Any(a => a is Fill && a.Box.Holds(f.Box, 5) && f.Box.Holds(a.Box, 5))).ToArray();
        var leaders = LeaderFinder.Find(views, photos, cancellation);
        others = [.. others.Where(o => !leaders.Any(l => l.Box.Holds(o.Box, 5))), .. leaders];
        others = [.. FinePattern.ToPhotos(others, sheet.Words)];
        others = [.. others, .. DashedFrameFinder.Find(views, [.. all.Concat(others).OfType<Photo>().Select(p => p.Box)], cancellation)];
        var around = all.Concat(others.Where(o => o is not Rule)).Select(s => s.Box).ToArray();
        return [.. fills, .. others.Where(o => o is not Rule { Thickness: < Thick } rule || !around.Any(b => IsEdge(rule, b)))];
    }

    /// <summary>The shapes, and those inside of them.</summary>
    public static IEnumerable<Shape> WithInner(IEnumerable<Shape> shapes) =>
        shapes.SelectMany(s => s is Fill fill ? WithInner(fill.Children).Prepend(s) : [s]);

    private static Shape[] WithoutLetters(IEnumerable<Shape> shapes, IReadOnlyList<SheetWord> words) =>
        [.. shapes.Where(s => !ReadShapes.IsLetters(s, words))
            .Select(s => s is Fill fill ? fill with { Children = WithoutLetters(fill.Children, words) } : s)];

    private static bool IsSame(Box a, Box b) =>
        Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) + Math.Abs(a.Width - b.Width) + Math.Abs(a.Height - b.Height) < 16;

    private static bool IsPartOf(Rule part, Rule whole) =>
        part.IsUpright == whole.IsUpright && Math.Max(part.Box.Width, part.Box.Height) < Math.Max(whole.Box.Width, whole.Box.Height) && whole.Box.Holds(part.Box, 2)
        && part.Line.Apart(whole.Line) < SameColor && part.Thickness < SameThickness * whole.Thickness;

    private static bool IsEdge(Rule rule, Box box) => rule.IsUpright
        ? rule.Box.MiddleY > box.Y - 6 && rule.Box.MiddleY < box.Bottom + 6 && Math.Min(Math.Abs(rule.Box.X - box.X), Math.Abs(rule.Box.X - box.Right)) < 6
        : rule.Box.MiddleX > box.X - 6 && rule.Box.MiddleX < box.Right + 6 && Math.Min(Math.Abs(rule.Box.Y - box.Y), Math.Abs(rule.Box.Y - box.Bottom)) < 6;
}
