using PrinterApp.Imaging;

namespace PrinterApp.Editing.Inspection;

/// <summary>
/// Tells a sheet that stopped moving in the feeder on bare paper, where no letter leaves a stripe. The grain of moving paper
/// changes as much down the page as across it. Once the sheet has stopped, it only changes across.
/// </summary>
internal static class StillGrain
{
    /// <summary>In lines.</summary>
    private const int Band = 8;

    /// <summary>Out of 256: anything darker is no bare paper.</summary>
    private const int Paper = 200;

    /// <summary>Out of 256, from one pixel to the next: more is the edge of something, not grain.</summary>
    private const int Grain = 8;

    /// <summary>Out of 256, on average: with less, the scanner has whitened the paper, and nothing tells.</summary>
    private const double Faintest = 0.15;

    /// <summary>How many times more the grain changes across than down: about 5 on sheets that stopped, and 1 on others.</summary>
    private const double Still = 3;

    /// <summary>The same for a single band, which noise may blur.</summary>
    private const double StillBand = 2, MovingBand = 1.5;

    /// <summary>Of the height of the page.</summary>
    private const double Shortest = 0.25;

    /// <summary>In bands: some scanners end the picture with a few empty lines.</summary>
    private const int Ends = 3;

    /// <summary>In bands without any ink, above the stop. Around letters, compression would pass for moving grain.</summary>
    private const int FewestMoving = 3;

    /// <summary>
    /// Out of 256, between the paper above the stop and below it: 0.3 to 1.2 on sheets that stopped. Past the foot of a sheet
    /// shorter than the page, some scanners read their own backing, which does not move either, but is seldom as white.
    /// </summary>
    private const double SamePaper = 2;

    public static bool IsSeen(PixelImage gray, InkMap map, int edge)
    {
        var bands = gray.Height / Band;
        var foot = bands;
        while (foot > bands - Ends && foot > 0 && !IsStill(Measure(gray, foot - 1, edge))) foot--;
        var first = foot;
        var (allAcross, allDown, allLevels) = (0.0, 0.0, 0.0);
        for (; first > 0; first--)
        {
            var grain = Measure(gray, first - 1, edge);
            if (!IsStill(grain)) break;
            allAcross += grain.Across;
            allDown += grain.Down;
            allLevels += grain.Level;
        }
        if (foot - first < Shortest * bands || allAcross < Still * allDown) return false;

        // A sheet moves at first. Still from top to foot is a dirty reading glass.
        var (moving, bare, level) = (0, 0, 0.0);
        for (var band = 0; band < first; band++)
        {
            if (HasInk(map, band - 1) || HasInk(map, band) || HasInk(map, band + 1)) continue;
            bare++;
            var grain = Measure(gray, band, edge);
            if (grain.Across < Faintest || grain.Across >= MovingBand * grain.Down) continue;
            moving++;
            level = grain.Level;
        }
        return moving >= FewestMoving && moving * 2 > bare && Math.Abs(level - allLevels / (foot - first)) <= SamePaper;
    }

    private static bool IsStill((double Across, double Down, double Level) grain) => grain.Across >= Faintest && grain.Across >= StillBand * grain.Down;

    /// <summary>How much bare paper changes from one pixel to the next, on average, and how light it is. Nothing when there is too little of it.</summary>
    private static (double Across, double Down, double Level) Measure(PixelImage gray, int band, int edge)
    {
        var (across, down, levels, count) = (0L, 0L, 0L, 0);
        for (var y = band * Band; y < Math.Min(gray.Height - 1, (band + 1) * Band); y++)
        {
            var line = gray.Line(y);
            var next = gray.Line(y + 1);
            for (var x = edge; x < line.Length - edge - 1; x++)
            {
                var (right, below) = (Math.Abs(line[x] - line[x + 1]), Math.Abs(line[x] - next[x]));
                if (line[x] <= Paper || right >= Grain || below >= Grain) continue;
                across += right;
                down += below;
                levels += line[x];
                count++;
            }
        }
        return count < gray.Width * Band / 4 ? (0, 0, 0) : ((double)across / count, (double)down / count, (double)levels / count);
    }

    private static bool HasInk(InkMap map, int band)
    {
        for (var y = Math.Max(0, band * Band); y < Math.Min(map.Height, (band + 1) * Band); y++) if (map.Line(y).Contains(true)) return true;
        return false;
    }
}
