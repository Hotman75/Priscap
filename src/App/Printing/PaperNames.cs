using System.Globalization;
using System.Text.RegularExpressions;
using PrinterApp.Bridge.Contract;

namespace PrinterApp.App.Printing;

/// <summary>Reads the standard names of paper sizes, such as "iso_a4_210x297mm" or "na_letter_8.5x11in".</summary>
internal static partial class PaperNames
{
    private const double MillimetersPerInch = 25.4;

    /// <returns>Null for a name of another form, and for the limits of the custom sizes.</returns>
    public static PaperSize? Read(string name)
    {
        if (name.StartsWith("custom_m", StringComparison.Ordinal) || Form().Match(name) is not { Success: true } match) return null;
        var unit = match.Groups["unit"].Value == "in" ? MillimetersPerInch : 1;
        return Side("width") is { } width && Side("height") is { } height ? new(name, width, height) : null;

        double? Side(string group) =>
            double.TryParse(match.Groups[group].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) && value > 0
                ? Math.Round(value * unit, 2) : null;
    }

    [GeneratedRegex(@"^[a-z]+_.+_(?<width>[\d.]+)x(?<height>[\d.]+)(?<unit>mm|in)$", RegexOptions.CultureInvariant)]
    private static partial Regex Form();
}
