using System.Globalization;
using PrinterApp.Devices.Capabilities;

namespace PrinterApp.Scanning;

/// <summary>Chooses how to scan from what the scanner announces.</summary>
public static class ScanTicketBuilder
{
    private const string ColorMode = "RGB24", GrayMode = "Grayscale8";
    private const int UsualResolution = 300;

    /// <summary>Those offered within a range.</summary>
    private static readonly int[] Common = [75, 100, 150, 200, 300, 600, 1200];

    /// <summary>The sources that the scanner has, the glass first.</summary>
    public static IReadOnlyList<ScanSource> Sources(CapabilitySet scanner)
    {
        ArgumentNullException.ThrowIfNull(scanner);
        var names = scanner[CapabilityIds.ScanSources]?.Values ?? [];
        return [.. Enum.GetValues<ScanSource>().Where(s => names.Contains(s.CapabilityName()))];
    }

    /// <summary>The resolutions of a source, from the lowest. A range gives the usual ones that it holds.</summary>
    public static IReadOnlyList<int> Resolutions(CapabilitySet scanner, ScanSource source)
    {
        ArgumentNullException.ThrowIfNull(scanner);
        return [.. (scanner[CapabilityIds.ScanResolutions(source.CapabilityName())]?.Values ?? []).SelectMany(Read).Distinct().Order()];
    }

    /// <summary>What a source can tell apart. Both when it does not say.</summary>
    public static IReadOnlyList<ScanColor> Colors(CapabilitySet scanner, ScanSource source)
    {
        ArgumentNullException.ThrowIfNull(scanner);
        var modes = scanner[CapabilityIds.ScanColorModes(source.CapabilityName())]?.Values ?? [];
        if (modes.Count == 0) return Enum.GetValues<ScanColor>();
        return [.. Enum.GetValues<ScanColor>().Where(c => modes.Contains(c == ScanColor.Color ? ColorMode : GrayMode))];
    }

    /// <returns>Null when the scanner lacks this source, or offers nothing the app can read.</returns>
    public static ScanTicket? Build(ScanSettings settings, CapabilitySet scanner)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(scanner);
        if (!Sources(scanner).Contains(settings.Source)) return null;

        var source = settings.Source.CapabilityName();
        var modes = Values(CapabilityIds.ScanColorModes(source));
        var formats = Values(CapabilityIds.ScanFormats(source));
        // Without a list, the scanner is asked for what all of them do.
        var known = ScanFormats.All.Where(f => formats.Contains(f.MimeType())).ToList();
        if (formats.Count > 0 && known.Count == 0) return null;

        bool takesColor = modes.Count == 0 || modes.Contains(ColorMode), takesGray = modes.Count == 0 || modes.Contains(GrayMode);
        if (!takesColor && !takesGray) return null;
        var color = settings.Color == ScanColor.Color && takesColor || !takesGray ? ScanColor.Color : ScanColor.Gray;

        var intent = settings.Content.ToString();
        return new(
            settings with
            {
                Color = color,
                Resolution = Closest(Resolutions(scanner, settings.Source), settings.Resolution),
                Area = Area(settings.Area, Values(CapabilityIds.ScanArea(source))),
            },
            known.Count > 0 ? known[0] : ScanFormat.Jpeg,
            color == ScanColor.Color ? ColorMode : GrayMode,
            Values(CapabilityIds.ScanIntents(source)).Contains(intent) ? intent : null,
            Values(CapabilityIds.ScanVersion) is [var version, ..] ? version : null);

        IReadOnlyList<string> Values(string id) => scanner[id]?.Values ?? [];
    }

    /// <summary>Between two resolutions as close to the wish, the finer one.</summary>
    private static int Closest(IReadOnlyList<int> offered, int wanted) =>
        offered.Count == 0 ? UsualResolution : offered.MinBy(r => (Math.Abs(r - wanted), -r));

    private static ScanArea? Area(ScanArea? wanted, IReadOnlyList<string> largest)
    {
        if (largest is not [var size, ..] || size.Split('x') is not [var x, var y] || Number(x) is not > 0 || Number(y) is not > 0) return wanted;
        var all = new ScanArea(0, 0, Number(x)!.Value, Number(y)!.Value);
        return wanted?.Within(all.Width, all.Height) ?? all;
    }

    /// <summary>The value is "300x300" or a range such as "75-1200". Both axes must be equal: the app keeps square dots.</summary>
    private static IEnumerable<int> Read(string value)
    {
        if (value.Split('-') is [var low, var high])
        {
            int? min = Number(low), max = Number(high);
            return Common.Where(r => r >= min && r <= max);
        }
        return value.Split('x') is [var x, var y] && x == y && Number(x) is > 0 and var side ? [side] : [];
    }

    private static int? Number(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
}
