using PrinterApp.Imaging;

namespace PrinterApp.Editing.Inspection;

/// <summary>
/// Tells a sheet that stopped moving in the feeder while the scanner kept reading: the same line, seen over and over,
/// fills the page to its foot. The scanner may well say that all went fine.
/// </summary>
internal static class StuckSheet
{
    /// <summary>In lines. Looked at together, so that the noise of the sensor evens out.</summary>
    private const int Band = 8;

    /// <summary>Out of 256: a smaller difference at one place of two bands is only noise, even that of a poor sensor.</summary>
    private const double Quiet = 4;

    /// <summary>Out of 256, on average between two bands: what noise and compression leave.</summary>
    private const double Same = 1;

    /// <summary>The same, between a band and the foot of the page. The lamp varies a little; lines that lean go much further.</summary>
    private const double Drift = 2.5;

    /// <summary>Of the height of the page.</summary>
    private const double Shortest = 0.25;

    /// <summary>
    /// A stopped line of text leaves many stripes. The rules of a table, or a few grains of dust on the reading glass, leave fewer.
    /// A sheet that stopped between two lines leaves none: see <see cref="StillGrain"/>. One that stopped on a photo leaves a few wide ones, and is not told.
    /// </summary>
    private const int FewestStripes = 12;

    /// <summary>Of the ink at the foot of the page, from 0 to 1.</summary>
    private const double MostStripes = 0.5;

    /// <summary>In bands: taller than a letter, so that only what runs down the page goes through.</summary>
    private const int Beyond = 3;

    /// <summary>In bands: some scanners end the picture with a few empty lines.</summary>
    private const int Ends = 3;

    public static bool IsSeen(PixelImage gray, InkMap map)
    {
        var bands = gray.Height / Band;
        for (var foot = bands; foot > Math.Max(Beyond, bands - Ends); foot--)
            if (IsSeen(gray, map, foot)) return true;
        return false;
    }

    /// <param name="bands">Those to look at, from the top.</param>
    private static bool IsSeen(PixelImage gray, InkMap map, int bands)
    {
        if (CountStripes(Middle(map, bands - 1)) < FewestStripes) return false;
        var (foot, below, above) = (new double[gray.Width], new double[gray.Width], new double[gray.Width]);
        Average(gray, bands - 1, foot);
        foot.CopyTo(below, 0);
        var first = bands - 1;
        for (; first > 0; first--)
        {
            Average(gray, first - 1, above);
            if (Difference(above, below) > Same || Difference(above, foot) > Drift) break;
            (below, above) = (above, below);
        }
        // A sheet moves at first. The same from top to foot is a drawing, or a dirty glass.
        return bands - first >= Shortest * bands && first > Beyond
            // A small line of text cut by the foot of the page, under bare paper.
            && Shared(map, bands - 1, first, first) >= MostStripes
            // Ruled paper, a table, or a dirty glass: the stripes were there before.
            && Shared(map, bands - 1, first - 1 - Beyond, first - 2) < MostStripes;
    }

    private static double Difference(double[] one, double[] other)
    {
        var sum = 0.0;
        for (var x = 0; x < one.Length; x++)
        {
            var difference = Math.Abs(one[x] - other[x]);
            if (difference > Quiet) sum += difference;
        }
        return sum / one.Length;
    }

    private static ReadOnlySpan<bool> Middle(InkMap map, int band) => map.Line(Top(map.Height, band) + Band / 2);

    private static int Top(int height, int band) => height % Band + band * Band;

    /// <summary>How much of the ink of a band, from 0 to 1, goes on through all of the lines of others. Lines may lean a little.</summary>
    private static double Shared(InkMap map, int band, int from, int to)
    {
        var ink = Middle(map, band);
        var (all, shared) = (0, 0);
        for (var x = 0; x < ink.Length; x++)
        {
            if (!ink[x]) continue;
            all++;
            var goesOn = true;
            for (var y = Top(map.Height, from); goesOn && y < Top(map.Height, to + 1); y++)
                goesOn = map.Line(y)[Math.Max(0, x - 1)..Math.Min(ink.Length, x + 2)].Contains(true);
            if (goesOn) shared++;
        }
        return (double)shared / all;
    }

    /// <summary>Counted from the foot, so that the last lines of the page are always looked at.</summary>
    private static void Average(PixelImage gray, int band, double[] levels)
    {
        Array.Clear(levels);
        var top = Top(gray.Height, band);
        for (var y = top; y < top + Band; y++)
        {
            var line = gray.Line(y);
            for (var x = 0; x < levels.Length; x++) levels[x] += (double)line[x] / Band;
        }
    }

    private static int CountStripes(ReadOnlySpan<bool> line)
    {
        var count = 0;
        for (var x = 0; x < line.Length; x++) if (line[x] && (x == 0 || !line[x - 1])) count++;
        return count;
    }
}
