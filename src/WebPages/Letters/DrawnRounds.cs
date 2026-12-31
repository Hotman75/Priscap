using PrinterApp.Documents;

namespace PrinterApp.WebPages.Letters;

/// <summary>The round eyes of a drawing are read as letters. On a page without a real word, they stay a part of the picture.</summary>
internal static class DrawnRounds
{
    private const string Round = "Oo0Q°";

    /// <returns>None when all that was read on the page is a few circles.</returns>
    public static IReadOnlyList<PageWord> Drop(IReadOnlyList<PageWord> words) => words.All(w => IsRound(w.Text)) ? [] : words;

    private static bool IsRound(string text) => text.All(Round.Contains) && text.Length <= 2;
}
