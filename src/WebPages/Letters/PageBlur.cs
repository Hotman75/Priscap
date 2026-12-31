namespace PrinterApp.WebPages.Letters;

/// <summary>Measures how much a scan blurred the letters: the blur that makes the longest texts look the most like a font.</summary>
internal static class PageBlur
{
    private const int EnoughSegments = 10;

    /// <summary>In CSS pixels. The last one is that of a poor scan.</summary>
    private static readonly double[] Blurs = [0, 0.15, 0.3, 0.45, 0.6];

    /// <returns>In CSS pixels.</returns>
    public static double Find(IReadOnlyList<WebFont> fonts, IReadOnlyList<Segment> segments, CancellationToken cancellation)
    {
        var longest = segments.OrderByDescending(s => s.Length).Take(EnoughSegments).ToArray();
        var scores = new double[Blurs.Length];
        Parallel.For(0, Blurs.Length, new() { CancellationToken = cancellation }, i =>
        {
            var trials = new FontTrials(fonts, Blurs[i]);
            scores[i] = longest.Sum(s => trials.Of(s.Words).Select(t => t.Likeness).DefaultIfEmpty(0).Max());
        });
        return Blurs[Array.IndexOf(scores, scores.Max())];
    }
}
