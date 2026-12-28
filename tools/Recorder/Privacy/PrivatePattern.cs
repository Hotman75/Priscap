using System.Text.RegularExpressions;

namespace PrinterApp.Recorder.Privacy;

/// <summary>Finds known private values in a text, without taking a part of something else for one of them.</summary>
internal static partial class PrivatePattern
{
    /// <summary>Almost only zeros, or a short number: it could be a part of any other number.</summary>
    [GeneratedRegex("^(?:0+[0-9a-f]{1,3}|[0-9]{4,6})$", RegexOptions.IgnoreCase)]
    private static partial Regex CommonNumber();

    public static Regex Create(IEnumerable<(PrivateKind Kind, string Form)> forms)
    {
        List<string> free = [], words = [], numbers = [], fields = [];
        foreach (var (kind, form) in forms.OrderByDescending(f => f.Form.Length)) // the end of an address is also a value
        {
            var list = kind == PrivateKind.Host ? words
                : form.Length < PrivateFinder.SafeLength ? fields
                : kind != PrivateKind.MacEnd && CommonNumber().IsMatch(form) ? numbers
                : free;
            list.Add(Regex.Escape(form));
        }
        List<string> choices = [.. free];
        if (words.Count > 0) choices.Add(@$"(?<![\w-])(?:{string.Join('|', words)})(?![\w-])");
        if (numbers.Count > 0) choices.Add($"(?<![0-9a-z])(?:{string.Join('|', numbers)})(?![0-9a-z])");
        if (fields.Count > 0) choices.Add($"""(?<=(?:[>\["']|^)\s*)(?:{string.Join('|', fields)})(?=\s*(?:[<\]"']|$))""");
        return new(choices.Count == 0 ? "(?!)" : string.Join('|', choices), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
