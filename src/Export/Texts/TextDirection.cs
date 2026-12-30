using PrinterApp.Documents.Pdf.Writing;

namespace PrinterApp.Export.Texts;

/// <summary>Tells which way a whole page is read.</summary>
internal static class TextDirection
{
    /// <summary>The way of most words. Numbers say nothing: they go the same way everywhere.</summary>
    public static bool IsRightToLeft(IEnumerable<string> words) =>
        words.Sum(w => !HasLetters(w) ? 0 : WritingDirection.IsRightToLeft(w) ? 1 : -1) > 0;

    /// <summary>The way of one word, or that of its page when it has no letters.</summary>
    public static bool IsRightToLeft(string word, bool page) => HasLetters(word) ? WritingDirection.IsRightToLeft(word) : page;

    private static bool HasLetters(string word) => word.Any(char.IsLetter);
}
