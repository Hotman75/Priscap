namespace PrinterApp.Editing.Inspection;

/// <summary>
/// Finds how a page leans from the feet of its lines of text or, without text, from the edges of what was laid on the
/// glass: along the right direction they fall on a few lines, along any other they spread evenly.
/// </summary>
internal static class SlantFinder
{
    /// <summary>In degrees. A feeder or a hand does not lay a sheet more askew than that.</summary>
    private const double Largest = 10;

    private const double CoarseStep = 0.25;
    private const double FineStep = 0.05;

    /// <summary>How much better than the other directions the right one must be.</summary>
    private const double Clear = 1.5;

    /// <summary>In degrees, between two edges of a sheet. A lone line that leans was drawn so.</summary>
    private const double SquareWithin = 0.5;

    /// <summary>With fewer points, chance alone could draw a line.</summary>
    private const int FewestPoints = 150;

    /// <summary>Beyond, more points only take more time.</summary>
    private const int MostPoints = 40_000;

    /// <returns>In degrees, clockwise. Null when nothing tells.</returns>
    public static double? Find(InkMap map, CancellationToken cancellation)
    {
        // The lines of a page scanned sideways are upright.
        var (level, upright) = MeasureBoth(map, ofLarge: false, cancellation);
        var text = level.Clarity >= upright.Clarity ? level : upright;
        if (text.IsClear) return text.Angle;
        (level, upright) = MeasureBoth(map, ofLarge: true, cancellation);
        return level.IsClear && upright.IsClear && Math.Abs(level.Angle - upright.Angle) <= SquareWithin ? (level.Angle + upright.Angle) / 2 : null;
    }

    private static (Lean Level, Lean Upright) MeasureBoth(InkMap map, bool ofLarge, CancellationToken cancellation)
    {
        var upright = Measure(FindSides(map, ofLarge), map, cancellation);
        return (Measure(FindFeet(map, ofLarge), map, cancellation), upright with { Angle = -upright.Angle });
    }

    private readonly record struct Lean(double Angle, double Clarity)
    {
        public bool IsClear => Clarity >= Clear && Math.Abs(Angle) < Largest;
    }

    /// <summary>Where ink ends going down.</summary>
    private static List<(float Along, float Across)> FindFeet(InkMap map, bool ofLarge)
    {
        var points = new List<(float, float)>();
        for (var y = 0; y < map.Height - 1; y++)
        {
            var line = map.Line(y);
            var next = map.Line(y + 1);
            for (var x = 0; x < line.Length; x++) if (line[x] && !next[x] && map.IsLarge(x, y) == ofLarge) points.Add((x, y));
        }
        return points;
    }

    /// <summary>Where ink ends going right.</summary>
    private static List<(float Along, float Across)> FindSides(InkMap map, bool ofLarge)
    {
        var points = new List<(float, float)>();
        for (var y = 0; y < map.Height; y++)
        {
            var line = map.Line(y);
            for (var x = 0; x < line.Length - 1; x++) if (line[x] && !line[x + 1] && map.IsLarge(x, y) == ofLarge) points.Add((y, x));
        }
        return points;
    }

    private static Lean Measure(List<(float Along, float Across)> all, InkMap map, CancellationToken cancellation)
    {
        if (all.Count < FewestPoints) return default;
        var step = Math.Max(1, (all.Count + MostPoints - 1) / MostPoints);
        var points = step == 1 ? all : [.. all.Where((_, i) => i % step == 0)];
        var counts = new int[2 * (map.Width + map.Height)];

        var scores = new List<(double Angle, double Score)>();
        for (var i = -(int)(Largest / CoarseStep); i <= Largest / CoarseStep; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            scores.Add((i * CoarseStep, Score(points, i * CoarseStep, counts)));
        }
        var coarse = scores.MaxBy(s => s.Score);
        var best = coarse;
        for (var i = -(int)(CoarseStep / FineStep); i <= CoarseStep / FineStep; i++)
        {
            var angle = coarse.Angle + i * FineStep;
            var score = Score(points, angle, counts);
            if (score > best.Score) best = (angle, score);
        }
        var others = scores.Where(s => Math.Abs(s.Angle - best.Angle) > 1).Select(s => s.Score).Order().ToList();
        return new(best.Angle, best.Score / others[others.Count / 2]);
    }

    /// <summary>The more points share a line, the higher.</summary>
    private static double Score(List<(float Along, float Across)> points, double angle, int[] counts)
    {
        Array.Clear(counts);
        var (sin, cos) = ((float)Math.Sin(angle * Math.PI / 180), (float)Math.Cos(angle * Math.PI / 180));
        var middle = counts.Length / 2;
        foreach (var (along, across) in points) counts[middle + (int)MathF.Floor(across * cos - along * sin)]++;
        var sum = 0.0;
        foreach (var count in counts) sum += (double)count * count;
        return sum;
    }
}
