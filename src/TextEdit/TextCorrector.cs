using PrinterApp.Documents;
using PrinterApp.Imaging;

namespace PrinterApp.TextEdit;

/// <summary>
/// Writes a word of a page again, with the closest font of this computer, and moves what follows on its line. The paper
/// behind is made plain: it is a clean correction, and it does not pretend to be the paper of the original.
/// </summary>
public static class TextCorrector
{
    private const int WordsCompared = 6;

    /// <summary>The fonts of this computer that a word can be written with, in alphabetical order.</summary>
    public static IReadOnlyList<string> Families { get; } = [.. FontCatalog.Installed.Families.Select(f => f.Name).Order(StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>Whether this word can be written again: it is not if its line stands upright, or if its letters join.</summary>
    public static bool CanCorrect(PageWord word, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(word);
        return WordBox.From(word, width, height) is not null;
    }

    /// <param name="page">Drawn as it is seen, at 200 pixels per inch or more.</param>
    /// <param name="words">All those of the page.</param>
    /// <param name="index">The one to write again.</param>
    /// <param name="text">Empty to take the word away.</param>
    /// <param name="family">Null to choose the closest font.</param>
    /// <returns>Null if the word cannot be written again: its ink was not found, or no font has these letters.</returns>
    public static TextCorrection? Correct(
        PixelImage page, IReadOnlyList<PageWord> words, int index, string text, string? family = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, words.Count);
        if (!WritableText.IsWritable(text) || WordBox.From(words[index], page.Width, page.Height) is not { } target) return null;
        var line = SeenLine.Read(page, [.. words.Select(w => WordBox.From(w, page.Width, page.Height)).OfType<WordBox>()], target);
        if (line is null) return null;
        cancellation.ThrowIfCancellationRequested();
        var ranked = FontMatcher.Rank([.. line.Words.Take(WordsCompared)], text, FontCatalog.Installed, cancellation);
        var chosen = family is null ? (ranked.Count > 0 ? ranked[0] : null) : ranked.FirstOrDefault(m => m.Family.Equals(family, StringComparison.OrdinalIgnoreCase));
        if (chosen is null) return null;
        var (picture, place, fits) = new LineWriter(page, line, chosen).Write(text);
        return new(picture, place, chosen.Family, [.. ranked.Select(m => m.Family)], fits);
    }
}
