using System.Text;

namespace PrinterApp.App.Work;

/// <summary>Makes names that any version of Windows accepts, on any drive.</summary>
internal static class FileNames
{
    /// <summary>Leaves room for the folder, a number and the extension.</summary>
    private const int Longest = 120;

    private const string Forbidden = "<>:\"/\\|?*";

    private static readonly HashSet<string> Reserved = new(
        ["CON", "PRN", "AUX", "NUL", .. Enumerable.Range(1, 9).SelectMany(n => new[] { $"COM{n}", $"LPT{n}" })], StringComparer.OrdinalIgnoreCase);

    /// <param name="extension">With its dot. Dropped when the user typed it too.</param>
    /// <returns>Without an extension. Null when nothing is left of it.</returns>
    public static string? Clean(string typed, string extension)
    {
        var name = typed.Trim();
        if (name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) name = name[..^extension.Length];
        var kept = new StringBuilder(name.Length);
        foreach (var letter in name) kept.Append(char.IsControl(letter) || Forbidden.Contains(letter) ? ' ' : letter);
        name = string.Join(' ', kept.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (name.Length > Longest) name = name[..(char.IsHighSurrogate(name[Longest - 1]) ? Longest - 1 : Longest)];
        // Windows drops these at the end by itself, and the file would not be found again.
        name = name.TrimEnd('.', ' ');
        if (name.Length == 0) return null;
        return Reserved.Contains(name.Split('.')[0].TrimEnd()) ? "_" + name : name;
    }

    /// <summary>"Name", then "Name (2)" and so on, with a number for each file when there are several.</summary>
    public static IReadOnlyList<string> Of(string name, string extension, int files, int attempt)
    {
        var whole = attempt == 1 ? name : $"{name} ({attempt})";
        var digits = files.ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
        return files == 1 ? [whole + extension] : [.. Enumerable.Range(1, files).Select(n => $"{whole} - {n.ToString("D" + digits, System.Globalization.CultureInfo.InvariantCulture)}{extension}")];
    }
}
