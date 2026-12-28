namespace PrinterApp.Imaging.Ink;

/// <summary>
/// Lightens the filled areas of a picture. What is darker than its background, like text, keeps its darkest
/// tone; what is lighter stays lighter; the hue does not change.
/// </summary>
public sealed class InkSaver
{
    /// <summary>Backgrounds paler than this are the gray of a scan or a tint nobody would miss.</summary>
    private const double PalestKept = 0.04;

    /// <summary>What is darker than its background by less than this is grain, not text: it is lightened as much.</summary>
    private const double Grain = 0.06;

    /// <summary>On backgrounds darker than this, nothing readable is darker still: the darkest tone fades with them.</summary>
    private const double DarkestWithText = 0.85;

    private const int Levels = 256;

    /// <summary>For each background, then for each amount of ink, the amount left.</summary>
    private readonly byte[] _left = new byte[Levels * Levels];
    private readonly SolidMap _solids;

    public InkSaver(SolidMap solids, InkSaving saving)
    {
        ArgumentNullException.ThrowIfNull(solids);
        _solids = solids;
        var kept = saving switch
        {
            InkSaving.Balanced => 0.65,
            InkSaving.Strong => 0.40,
            _ => throw new ArgumentOutOfRangeException(nameof(saving)),
        };
        for (var solid = 0; solid < Levels; solid++)
        {
            var before = solid / 255.0;
            var after = Math.Max(0, before - PalestKept) / (1 - PalestKept) * kept;
            for (var ink = 0; ink < Levels; ink++)
            {
                var amount = ink / 255.0;
                var left = solid == 0 ? amount
                    : amount <= before ? amount * after / before
                    : Darker(amount, before, after, kept);
                _left[solid * Levels + ink] = (byte)Math.Round(left * 255);
            }
        }
    }

    private static double Darker(double amount, double before, double after, double kept)
    {
        var likeBackground = after + (amount - before) * kept;
        var grainEnd = before + Grain;
        if (amount <= grainEnd) return likeBackground;
        var contrast = Math.Clamp((1 - Grain - before) / (1 - Grain - DarkestWithText), 0, 1);
        var start = after + Grain * kept;
        var likeText = start + (amount - grainEnd) / (1 - grainEnd) * (1 - start);
        return likeBackground + (likeText - likeBackground) * contrast;
    }

    /// <param name="firstLine">The line of the side that comes first in <paramref name="band"/>.</param>
    public void Apply(PixelImage band, double dotsPerInch, int firstLine)
    {
        ArgumentNullException.ThrowIfNull(band);
        var solids = new byte[band.Width];
        for (var y = 0; y < band.Height; y++)
        {
            if (!_solids.Read(firstLine + y, dotsPerInch, solids)) continue;
            var line = band.Line(y);
            if (band.Format == PixelFormat.Gray8) SaveGray(line, solids);
            else SaveColor(line, solids);
        }
    }

    private void SaveGray(Span<byte> line, byte[] solids)
    {
        for (var x = 0; x < line.Length; x++) line[x] = (byte)(255 - _left[solids[x] * Levels + 255 - line[x]]);
    }

    private void SaveColor(Span<byte> line, byte[] solids)
    {
        for (var x = 0; x < solids.Length; x++)
        {
            var pixel = line.Slice(x * 3, 3);
            var ink = InkAmount.Of(pixel);
            if (ink == 0 || solids[x] == 0) continue;
            var left = _left[solids[x] * Levels + ink];
            for (var i = 0; i < 3; i++) pixel[i] = (byte)(255 - ((255 - pixel[i]) * left + ink / 2) / ink);
        }
    }
}
