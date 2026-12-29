using System.Globalization;
using System.Text;

namespace PrinterApp.Devices.Status;

/// <summary>Reads the words of a device without trusting their length or their form.</summary>
internal static class DeviceWords
{
    public const int LongestName = 80;

    private const int LongestMessage = 200;

    /// <summary>They only repeat the state.</summary>
    private static readonly string[] Empty = ["idle", "ready", "ready to print", "printer ready", "stopped", "printer stopped", "processing", "printing", "busy", "none", "unknown", "ok"];

    public static string Short(string text) => text.Trim() is { Length: > LongestName } trimmed ? trimmed[..LongestName] : text.Trim();

    /// <summary>Some languages cannot be written without these two.</summary>
    private static bool IsJoiner(Rune rune) => rune.Value is 0x200C or 0x200D;

    /// <summary>A sentence of the device, to be shown as it is: on one line, and never too long.</summary>
    /// <returns>Null when it tells nothing.</returns>
    public static string? Message(string? text)
    {
        // Marks that nobody sees could turn around the text that follows them.
        var visible = (text ?? "").EnumerateRunes().Where(r => IsJoiner(r) || Rune.GetUnicodeCategory(r) != UnicodeCategory.Format)
            .Select(r => Rune.IsControl(r) ? " " : r.ToString());
        var line = string.Join(' ', string.Concat(visible).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.', ' ');
        if (!line.Any(char.IsLetterOrDigit) || Empty.Contains(line.TrimEnd('!'), StringComparer.OrdinalIgnoreCase)) return null;
        if (line.Length <= LongestMessage) return line;
        var end = char.IsHighSurrogate(line[LongestMessage - 1]) ? LongestMessage - 1 : LongestMessage;
        return line[..end].TrimEnd() + "…";
    }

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
        fields.TryGetValue(name, out var text) && int.TryParse(text, CultureInfo.InvariantCulture, out var number) ? number : null;
}
