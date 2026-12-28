using System.Globalization;
using System.Text.RegularExpressions;

namespace PrinterApp.PrinterSim.Printing;

/// <summary>Self-describing paper names (PWG 5101.1), such as "iso_a4_210x297mm".</summary>
internal static partial class MediaNames
{
    [GeneratedRegex(@"_(\d+(?:\.\d+)?)x(\d+(?:\.\d+)?)(in|mm)$")]
    private static partial Regex Size();

    /// <returns>In hundredths of a millimetre, or null if the name does not say.</returns>
    public static (int Width, int Height)? Dimensions(string name)
    {
        if (Size().Match(name) is not { Success: true } match) return null;
        var unit = match.Groups[3].Value == "in" ? 2540 : 100;
        return (Length(match.Groups[1]), Length(match.Groups[2]));

        int Length(Group digits) => (int)Math.Round(double.Parse(digits.Value, CultureInfo.InvariantCulture) * unit);
    }

    /// <summary>Whether a printer takes this paper: named in its list, or custom and within its limits.</summary>
    public static bool IsSupported(string name, IReadOnlyCollection<string> supported)
    {
        if (supported.Contains(name)) return true;
        if (!name.StartsWith("custom_", StringComparison.Ordinal) || Dimensions(name) is not var (width, height)) return false;
        return Limit("custom_min_") is var (minWidth, minHeight) && Limit("custom_max_") is var (maxWidth, maxHeight)
            && width >= minWidth && width <= maxWidth && height >= minHeight && height <= maxHeight;

        (int, int)? Limit(string prefix) =>
            supported.FirstOrDefault(s => s.StartsWith(prefix, StringComparison.Ordinal)) is { } limit ? Dimensions(limit) : null;
    }
}
