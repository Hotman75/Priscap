using System.Globalization;
using System.Text;

namespace PrinterApp.Cli;

/// <summary>
/// What a device says could move the cursor, change the colors or reverse the reading order of a
/// terminal: nothing it sends goes to the screen as is.
/// </summary>
internal static class Printable
{
    /// <summary>One line where each invisible character shows as U+FFFD.</summary>
    public static string Line(string? text) =>
        text is null ? "" : string.Concat(text.EnumerateRunes().Select(r => IsInvisible(Rune.GetUnicodeCategory(r)) ? Rune.ReplacementChar : r));

    /// <summary>JSON already escapes the control characters, but not those that change the reading order. Nothing is lost.</summary>
    public static string Json(string json)
    {
        var text = new StringBuilder(json.Length);
        foreach (var rune in json.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) != UnicodeCategory.Format) text.Append(rune.ToString());
            else foreach (var unit in rune.ToString()) text.Append(CultureInfo.InvariantCulture, $"\\u{(int)unit:X4}");
        }
        return text.ToString();
    }

    private static bool IsInvisible(UnicodeCategory category) => category
        is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
}
