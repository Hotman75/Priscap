using System.Globalization;
using System.Text.RegularExpressions;

namespace PrinterApp.Recorder.Usage;

/// <summary>
/// What tells how, where and when a printer is used: not a secret, but nobody else's business.
/// The neutral values are the same in every answer.
/// </summary>
internal static partial class UsageRules
{
    public const string Language = "en", Country = "unitedStates", Day = "2000-01-01", Midnight = "T00:00:00";

    /// <summary>Of any counter that is not zero, and of the time since the last change.</summary>
    public const int Count = 100;

    /// <summary>In seconds, since the printer was switched on.</summary>
    public const int UpTime = 1000;

    private static readonly HashSet<string> Languages = ["DeviceLanguage", "PreferredLanguage"];

    private static readonly HashSet<string> Countries = ["CountryAndRegionName", "CountryName", "Country"];

    /// <summary>Numbers of a usage page that count nothing.</summary>
    private static readonly HashSet<string> NotCounters = ["PenStallNumber", "TijGenAndVersion", "StringId", "ModificationNumber", "SequenceNumber"];

    [GeneratedRegex(@"^[0-9]{4}-[0-9]{2}-[0-9]{2}(?<time>T.*)?$")]
    private static partial Regex Date();

    [GeneratedRegex(@"^[0-9]+(?:\.[0-9]+)?$")]
    private static partial Regex Number();

    [GeneratedRegex("(?:Impressions|PageCount|SheetCount)$")]
    private static partial Regex Counter();

    /// <param name="root">Name of the first element of the page.</param>
    /// <param name="parent">Name of the element that holds this one.</param>
    /// <returns>The same value if it tells nothing.</returns>
    public static string Neutral(string root, string parent, string name, string value)
    {
        if (parent == "Version") return value; // of the schema or of the firmware, date included
        if (Languages.Contains(name)) return Language;
        if (Countries.Contains(name)) return Country;
        if (Date().Match(value) is { Success: true } date) return Day + (date.Groups["time"].Success ? Midnight : "");
        if (!Number().IsMatch(value)) return value;
        var number = decimal.Parse(value, CultureInfo.InvariantCulture);
        if (name.Contains("Percentage", StringComparison.Ordinal)) return Text(Math.Round(number / 10, MidpointRounding.AwayFromZero) * 10);
        var isCounter = root.EndsWith("UsageDyn", StringComparison.Ordinal) ? !NotCounters.Contains(name) : Counter().IsMatch(name);
        return isCounter && number != 0 ? Text(Count) : value;
    }

    private static string Text(decimal number) => number.ToString("0", CultureInfo.InvariantCulture);
}
