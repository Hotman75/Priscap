using PrinterApp.WebPages.Shapes;

namespace PrinterApp.WebPages.Letters;

/// <summary>
/// Compares the words that were read alone with how fonts write them. Three readings may agree on a drawing that is not a text:
/// it is then shown as a picture.
/// </summary>
internal static class RereadCheck
{
    /// <summary>A real text is well above, in any font. A drawing taken for a text is well below.</summary>
    private const double LeastLikeness = 0.45;

    /// <returns>The words that look like what was read, and the shapes with the pictures of the others.</returns>
    public static (IReadOnlyList<SeenWord> Words, IReadOnlyList<Shape> Shapes) Check(IReadOnlyList<SeenWord> words, IReadOnlyList<Shape> shapes, FontTrials trials)
    {
        // All of a place goes with one of its words: its picture shows them all.
        var wrong = words.Where(w => w.ReadAgainIn is not null && !IsSignOfWord(w) && trials.Of([w]) is { Count: > 0 } all && all.Max(t => t.Likeness) < LeastLikeness)
            .Select(w => w.ReadAgainIn!.Value).ToHashSet();
        return wrong.Count == 0 ? (words, shapes)
            : ([.. words.Where(w => w.ReadAgainIn is not { } place || !wrong.Contains(place))], UnreadPictures.Place(shapes, wrong.Select(p => new Photo(p, IsUnread: true))));

        // A stroke is much the same in all fonts, and too small to compare: the word it was read with tells more.
        bool IsSignOfWord(SeenWord sign) => !WordFilter.IsWord(sign.Text) && words.Any(w => w.ReadAgainIn == sign.ReadAgainIn && WordFilter.IsWord(w.Text));
    }
}
