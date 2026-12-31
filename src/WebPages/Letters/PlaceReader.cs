using PrinterApp.Documents;
using PrinterApp.Documents.Reading;
using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Letters;

/// <summary>
/// Reads a small place of a sheet again, alone and larger: reading a whole page skips very short texts.
/// Written three times in a row, a short text is long enough.
/// </summary>
internal sealed class PlaceReader(Sheet sheet, ITextRecognizer recognizer, string language, CancellationToken cancellation)
{
    /// <summary>Read alone, these letters cannot be told from a figure, or from a line.</summary>
    private const string Doubtful = "oOlI|";

    /// <param name="place">In pixels of the picture.</param>
    /// <returns>Null when it cannot be read, or not each time the same: a text is never made up.</returns>
    public IReadOnlyList<SheetWord>? Read(PixelRectangle place)
    {
        cancellation.ThrowIfCancellationRequested();
        var copies = new VariedCopies(sheet.Picture.Cut(place));
        if (Math.Max(copies.Width, copies.Height) > recognizer.LongestSide) return null;
        IReadOnlyList<PageWord> words;
        try
        {
            words = recognizer.Read(copies.Draw(cancellation), language, cancellation);
        }
        catch (TextReadingException)
        {
            return null;
        }

        var whole = new Box(place.X / sheet.Scale, place.Y / sheet.Scale, place.Width / sheet.Scale, place.Height / sheet.Scale);
        var readings = new List<SheetWord>[VariedCopies.Count];
        for (var i = 0; i < readings.Length; i++) readings[i] = [];
        foreach (var word in words)
        {
            var (left, right) = (word.Start.X * copies.Width, word.End.X * copies.Width);
            var copy = copies.CopyAt((left + right) / 2);
            var (start, end) = (copies.Find(copy, left, word.Top.Y * copies.Height), copies.Find(copy, right, word.Start.Y * copies.Height));
            var box = Box.Between((place.X + start.X) / sheet.Scale, (place.Y + start.Y) / sheet.Scale, (place.X + end.X) / sheet.Scale, (place.Y + end.Y) / sheet.Scale);
            var read = new SheetWord(word.Text, box, word.IsFollowedBySpace) { ReadAgainIn = whole };
            if (read.Text.Length > 0) readings[copy].Add(read);
        }
        if (words.Count < VariedCopies.Count && Third(string.Concat(words.Select(w => w.Text.Trim()))) is { } third) return Accept(third, [new(third, whole, false) { ReadAgainIn = whole }]);
        string[] texts = [.. readings.Select(r => string.Join(' ', r.Select(w => w.Text))).Distinct()];
        return texts is [{ Length: > 0 } text] ? Accept(text, readings[0]) : null;
    }

    private static List<SheetWord>? Accept(string text, List<SheetWord> words) =>
        text.Length == 1 && Doubtful.Contains(text[0], StringComparison.Ordinal) ? null : words;

    /// <summary>Some figures are read as a single number, over all the copies.</summary>
    /// <returns>Null when the copies are not the same.</returns>
    private static string? Third(string text)
    {
        var length = text.Length / VariedCopies.Count;
        return length > 0 && string.Concat(Enumerable.Repeat(text[..length], VariedCopies.Count)) == text ? text[..length] : null;
    }
}
