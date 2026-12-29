namespace PrinterApp.Devices.Status;

/// <summary>Reads the words of a device without trusting their length or their form.</summary>
internal static class DeviceWords
{
    public const int LongestName = 80;

    public static string Short(string text) => text.Trim() is { Length: > LongestName } trimmed ? trimmed[..LongestName] : text.Trim();

    /// <summary>A keyword stays as it is; anything else could hold an address, a serial number or a name, and is not kept.</summary>
    public static string Keyword(string text) =>
        text.Length <= LongestName && text.All(c => char.IsAsciiLetterLower(c) || c is '-') ? text : "other";

    /// <summary>Splits "type=other;level=-2;name=auto".</summary>
    public static IReadOnlyDictionary<string, string> Fields(string text)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.IndexOf('=', StringComparison.Ordinal) is > 0 and var equal) fields.TryAdd(part[..equal].Trim(), part[(equal + 1)..].Trim());
        }
        return fields;
    }

    public static int? Number(this IReadOnlyDictionary<string, string> fields, string name) =>
        fields.TryGetValue(name, out var text) && int.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out var number) ? number : null;
}
