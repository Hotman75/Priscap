using PrinterApp.Documents;
using PrinterApp.Documents.Reading;
using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Letters;

/// <summary>
/// Reads a small place of a sheet again, alone and larger: reading a whole page skips very short texts.
/// Written three times in a row, a short text is long enough. An amount is read in two ways, and compared with its ink.
/// </summary>
internal sealed class PlaceReader(Sheet sheet, ITextRecognizer recognizer, string language, CancellationToken cancellation)
{
    /// <summary>Read alone, these letters cannot be told from a figure, or from a line.</summary>
    private const string Doubtful = "oOlI|";

    /// <summary>Of its height: a longer text is no amount.</summary>
    private const double LongestAmount = 12;

    private readonly AmountChooser _amounts = new(WebFont.Installed);

    /// <param name="place">In pixels of the picture.</param>
    /// <returns>Null when it cannot be read, or not each time the same: a text is never made up.</returns>
    public IReadOnlyList<SheetWord>? Read(PixelRectangle place)
    {
        cancellation.ThrowIfCancellationRequested();
        var part = sheet.Picture.Cut(place);
        var copies = new VariedCopies(part);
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
        string[] first = [.. readings.Select(r => string.Concat(r.Select(w => w.Text.Replace(" ", "", StringComparison.Ordinal))))];
        var third = words.Count < VariedCopies.Count ? Third(string.Concat(words.Select(w => w.Text.Trim()))) : null;
        if (IsMaybeAmount(first) && WordInk.Read(part, new(0, 0, part.Width / sheet.Scale, part.Height / sheet.Scale), sheet.Scale, isCrossed: true) is { } ink && ink.Box.Width < LongestAmount * ink.Box.Height)
        {
            string[] all = [.. first, .. third is null ? [] : Enumerable.Repeat(third, VariedCopies.Count), .. ReadCarried(part)];
            if (_amounts.Choose(part, ink, all, cancellation) is { } amount)
                return [new(amount, ink.Box with { X = whole.X + ink.Box.X, Y = whole.Y + ink.Box.Y }, false) { ReadAgainIn = whole }];
            // Read each time the same, a wrong figure is still a wrong one. Letters alone are a short word.
            if (all.Any(t => t.Any(char.IsAsciiDigit) && AmountGuess.From(t).Count > 0)) return null;
        }
        if (third is not null) return Accept(third, [new(third, whole, false) { ReadAgainIn = whole }]);
        string[] texts = [.. readings.Select(r => string.Join(' ', r.Select(w => w.Text))).Distinct()];
        return texts is [{ Length: > 0 } text] ? Accept(text, readings[0]) : null;
    }

    /// <summary>Whether the copies were not read, or not the same, or as something that has figures.</summary>
    private static bool IsMaybeAmount(string[] texts) => texts.Distinct().Count() > 1 || texts[0].Length == 0 || AmountGuess.From(texts[0]).Count > 0;

    /// <returns>The text of each copy, without spaces.</returns>
    private string[] ReadCarried(PixelImage part)
    {
        var texts = Enumerable.Repeat("", CarriedCopies.Count).ToArray();
        if (WordInk.Read(part, new(0, 0, part.Width, part.Height), 1, isCrossed: true) is not { } ink) return texts;
        var copies = new CarriedCopies(part, ink, WebFont.Installed[0]);
        if (Math.Max(copies.Width, copies.Height) > recognizer.LongestSide) return texts;
        try
        {
            foreach (var word in recognizer.Read(copies.Draw(cancellation), language, cancellation))
                if (copies.CopyAt((word.Start.X + word.End.X) / 2 * copies.Width, (word.Start.Y + word.Top.Y) / 2 * copies.Height) is { } copy) texts[copy] += word.Text.Replace(" ", "", StringComparison.Ordinal);
        }
        catch (TextReadingException)
        {
            // The other copies may be enough.
        }
        return texts;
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
