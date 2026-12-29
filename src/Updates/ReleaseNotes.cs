using System.Text.RegularExpressions;

namespace PrinterApp.Updates;

/// <summary>What is new, one sentence each, in the languages of the app.</summary>
public sealed partial record ReleaseNotes(IReadOnlyList<string> English, IReadOnlyList<string> French)
{
    private const int MostNotes = 12, LongestNote = 300;

    /// <summary>
    /// Reads the list items of a published text. Under a title "English" or "Français" they are in that language.
    /// Without the title of a language, it gets the notes of the other one.
    /// </summary>
    public static ReleaseNotes Parse(string? markdown)
    {
        List<string> english = [], french = [];
        var current = english;
        foreach (var line in (markdown ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith('#'))
                current = line.TrimStart('#').Trim().Equals("Français", StringComparison.OrdinalIgnoreCase) ? french : english;
            else if ((line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal)) && current.Count < MostNotes)
                current.Add(PlainText(line[2..]));
        }
        return new(english.Count > 0 ? english : french, french.Count > 0 ? french : english);
    }

    private static string PlainText(string markdown)
    {
        var text = Link().Replace(markdown, "$1").Replace("**", "", StringComparison.Ordinal).Replace("`", "", StringComparison.Ordinal).Trim();
        return text.Length <= LongestNote ? text : $"{text[..LongestNote].TrimEnd()}…";
    }

    [GeneratedRegex(@"\[([^\]]*)\]\([^)]*\)")]
    private static partial Regex Link();
}
