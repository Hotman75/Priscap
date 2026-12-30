namespace PrinterApp.Export.Texts;

/// <summary>Measures how thick the strokes of a word are: those of bold letters are about half as thick again.</summary>
internal static class StrokeWidth
{
    /// <summary>Fewer strokes than that say nothing sure.</summary>
    private const int LeastRuns = 12;

    /// <returns>In pixels. Null when there is too little to measure.</returns>
    public static double? Of(PageInk word)
    {
        List<double> runs = [];
        for (var y = 0; y < word.Height; y++)
        {
            // The edges of a stroke are gray: they count for the part that they cover.
            var (run, isStroke) = (0.0, false);
            for (var x = 0; x <= word.Width; x++)
            {
                var ink = x < word.Width ? word[x, y] : 0;
                if (ink > 0.1)
                {
                    run += ink;
                    isStroke |= ink > 0.5;
                    continue;
                }
                if (isStroke) runs.Add(run);
                (run, isStroke) = (0, false);
            }
        }
        if (runs.Count < LeastRuns) return null;
        // Bars, as those of t or e, make long runs: most of the others are upright strokes.
        runs.Sort();
        return runs[runs.Count * 2 / 5];
    }
}
