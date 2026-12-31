using System.Globalization;
using System.Text;

namespace PrinterApp.WebPages.Html;

/// <summary>Names for the elements that others point to, each used once in the file.</summary>
internal sealed class ElementIds
{
    private const int Longest = 30;

    private readonly HashSet<string> _taken = [];

    /// <param name="text">What the name is made from.</param>
    public string Take(string text)
    {
        var name = new StringBuilder();
        foreach (var letter in text.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (name.Length == Longest) break;
            if (char.IsAsciiLetterOrDigit(letter)) name.Append(letter);
            else if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark && name.Length > 0 && name[^1] != '-') name.Append('-');
        }
        var wanted = name.ToString().Trim('-');
        if (wanted.Length == 0) wanted = "field";
        var unique = wanted;
        for (var i = 2; !_taken.Add(unique); i++) unique = string.Create(CultureInfo.InvariantCulture, $"{wanted}-{i}");
        return unique;
    }
}
