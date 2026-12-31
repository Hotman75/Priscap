using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Shapes;

/// <summary>Finds the frames whose four sides are made of dashes, or of dots.</summary>
internal static class DashedFrameFinder
{
    /// <summary>The second one is for a light line.</summary>
    private static readonly double[] Contrasts = [110, 40];

    /// <summary>In fine pixels.</summary>
    private const int LongestDash = 40, ThickestDash = 8, LongestStep = 64;

    private const int LeastDashes = 4;

    /// <param name="photos">The grain of a printed one has thousands of dots in line.</param>
    public static IReadOnlyList<Frame> Find(SheetViews views, IReadOnlyList<Box> photos, CancellationToken cancellation)
    {
        List<Frame> all = [];
        var steps = new EvenSteps(LongestStep, LeastDashes);
        foreach (var contrast in Contrasts)
        {
            var pieces = new Blobs(views.FindInk(contrast, cancellation)).All
                .Where(b => b.Count > 1 && !photos.Any(p => p.HoldsMiddleOf(b.Box.Halved()))).Select(b => b.Box).ToArray();
            Side[] level = [.. steps.Level(pieces.Where(b => b is { Width: <= LongestDash, Height: <= ThickestDash } && b.Width >= b.Height * 0.8), cancellation).Select(Side.Level)];
            Side[] upright = [.. steps.Upright(pieces.Where(b => b is { Height: <= LongestDash, Width: <= ThickestDash } && b.Height >= b.Width * 0.8), cancellation).Select(Side.Upright)];
            all.AddRange(FindFrames(views, level, upright, cancellation).Where(f => !all.Any(a => a.Box.Holds(f.Box, 6) || f.Box.Holds(a.Box, 6))).ToArray());
        }
        return all;
    }

    /// <summary>Two level sides and two upright ones, whose ends meet.</summary>
    private static IEnumerable<Frame> FindFrames(SheetViews views, Side[] level, Side[] upright, CancellationToken cancellation)
    {
        foreach (var top in level.OrderBy(s => s.At))
        {
            cancellation.ThrowIfCancellationRequested();
            // In a printed grain there are thousands of level lines, and hardly any with both corners.
            Side[] lefts = [.. upright.Where(u => u.Starts(top.At) && Meets(u, top.From, top))], rights = [.. upright.Where(u => u.Starts(top.At) && Meets(u, top.To, top))];
            if (lefts.Length == 0 || rights.Length == 0) continue;
            foreach (var bottom in level.Where(b => b.At > top.At + LongestStep / 2 && top.Goes(b.From, b.To)).OrderBy(b => b.At))
            {
                if (lefts.FirstOrDefault(s => s.Ends(bottom.At)) is not { } left || rights.FirstOrDefault(s => s.Ends(bottom.At)) is not { } right || left == right) continue;
                var dashes = top.Dashes.Concat(bottom.Dashes).Concat(left.Dashes).Concat(right.Dashes).ToArray();
                List<Shade> shades = [.. dashes.Select(d => views.Fine.Near(d.MiddleX, d.MiddleY))];
                var thickness = Math.Max(1, Math.Round(Figures.Median(dashes.Select(d => Math.Min(d.Width, d.Height))) / 2));
                yield return new(Box.Between(left.At, top.At, right.At, bottom.At).Halved(), Shade.MedianOfDarkest(shades, 2), thickness, 0, IsDashed: true);
                break;
            }
        }
    }

    private static bool Meets(Side upright, double end, Side level) => Math.Abs(upright.At - end) <= level.Reach;

    /// <param name="At">Across the line.</param>
    /// <param name="From">Along the line, as <paramref name="To"/>.</param>
    private sealed record Side(double At, double From, double To, IReadOnlyList<Box> Dashes)
    {
        /// <summary>How far from a corner the first dash may be: that corner is often one piece, with a dash on each side.</summary>
        public double Reach { get; } = 2 * (To - From) / Dashes.Count + 4;

        public bool Starts(double from) => Math.Abs(From - from) <= Reach;

        public bool Ends(double to) => Math.Abs(To - to) <= Reach;

        public bool Goes(double from, double to) => Starts(from) && Ends(to);

        public static Side Level(List<Box> dashes) => new(Figures.Median(dashes.Select(d => d.MiddleY)), dashes[0].X, dashes[^1].Right, dashes);

        public static Side Upright(List<Box> dashes) => new(Figures.Median(dashes.Select(d => d.MiddleX)), dashes[0].Y, dashes[^1].Bottom, dashes);
    }
}
