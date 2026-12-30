using System.Text;

namespace PrinterApp.Export.Texts;

/// <summary>Finds the size of letters from how high a line is: a line without tall letters is lower than the others.</summary>
internal static class LetterSize
{
    /// <summary>How far letters such as p go under the others, for a size of one.</summary>
    public const double Below = 0.21;

    private const double Tall = 0.72, Small = 0.52;

    private const string TallLetters = "bdfhijklt", LowLetters = "gjpqy", Marks = "()[]{}|/";

    /// <param name="height">From the top of the highest letter to the foot of the lowest.</param>
    /// <returns>The size, and how far the lowest letter goes under the others.</returns>
    public static (double Size, double Under) Of(string text, double height)
    {
        var isTall = false;
        var isLow = false;
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune)) continue;
            var sign = rune.Value < 128 ? (char)rune.Value : '\0';
            var isMark = Marks.Contains(sign, StringComparison.Ordinal);
            // Accents, and the signs of the other writings, take all the height.
            isTall |= isMark || rune.Value >= 128 || Rune.IsUpper(rune) || Rune.IsDigit(rune) || TallLetters.Contains(sign, StringComparison.Ordinal);
            isLow |= isMark || LowLetters.Contains(sign, StringComparison.Ordinal);
        }
        var size = height / ((isTall ? Tall : Small) + (isLow ? Below : 0));
        return (size, isLow ? size * Below : 0);
    }
}
