using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Shapes;

/// <summary>Finds the lines made of dots, or of short dashes: many small pieces at even steps.</summary>
internal static class LeaderFinder
{
    /// <summary>The second one is for light dots, the first one for dots that nearly touch each other.</summary>
    private static readonly double[] Contrasts = [110, 40];

    /// <summary>In fine pixels.</summary>
    private const int LargestDot = 12, LongestStep = 20;

    private const int LeastDots = 12;

    /// <param name="photos">Where the grain of a printed picture could look like dots.</param>
    public static IReadOnlyList<Rule> Find(SheetViews views, IReadOnlyList<Box> photos, CancellationToken cancellation)
    {
        List<Rule> all = [];
        foreach (var contrast in Contrasts)
        {
            var found = FindLines(new Blobs(views.FindInk(contrast, cancellation)), cancellation).Select(l => Describe(views, l));
            all.AddRange(found.Where(r => !all.Any(a => a.Box.Holds(r.Box, 6) || r.Box.Holds(a.Box, 6)) && !photos.Any(p => p.Holds(r.Box))).ToArray());
        }
        return all;
    }

    private static IEnumerable<List<Box>> FindLines(Blobs blobs, CancellationToken cancellation) =>
        new EvenSteps(LongestStep, LeastDots).Level(blobs.All.Where(b => b is { Width: <= LargestDot, Height: <= LargestDot / 2, Count: > 1 }).Select(b => b.Box), cancellation);

    private static Rule Describe(SheetViews views, List<Box> dots)
    {
        List<Shade> shades = [.. dots.Select(d => views.Fine.Near(d.MiddleX, d.MiddleY))];
        return new(Box.Around(dots).Halved(), Shade.MedianOfDarkest(shades, 2), Math.Max(1, Math.Round(Figures.Median(dots.Select(d => d.Height)) / 2)), IsDotted: true);
    }
}
