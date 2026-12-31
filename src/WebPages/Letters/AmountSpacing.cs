namespace PrinterApp.WebPages.Letters;

/// <summary>
/// Gives an amount or a time back the spaces that reading dropped, as « 15h15 » for « 15 h 15 ».
/// Its ink is then as wide as what is written, so it also gets its true size.
/// </summary>
internal static class AmountSpacing
{
    /// <summary>How much more the ink must look like the text with spaces.</summary>
    private const double Clearly = 0.05;

    public static List<Segment> Fix(IReadOnlyList<Segment> segments, FontTrials trials) =>
        [.. segments.Select(s => s.Words.Any(IsTight) ? new Segment([.. s.Words.Select(w => IsTight(w) ? Fix(w, trials) : w)]) : s)];

    /// <summary>A figure alone has no place for a space.</summary>
    private static bool IsTight(SeenWord word) => AmountGuess.IsAmount(word.Drawn) && AmountGuess.Spaced(word.Drawn, word.Ink.Gaps).Skip(1).Any();

    private static SeenWord Fix(SeenWord word, FontTrials trials)
    {
        var all = AmountGuess.Spaced(word.Drawn, word.Ink.Gaps).Select(text => (Text: text, Likeness: Likeness(word with { Drawn = text }, trials))).ToArray();
        var best = all.MaxBy(a => a.Likeness);
        if (best.Likeness < all[0].Likeness + Clearly) return word;
        // Other signs may stand on both sides of the amount.
        var at = word.Text.IndexOf(word.Drawn, StringComparison.Ordinal);
        return word with { Text = string.Concat(word.Text.AsSpan(0, at), best.Text, word.Text.AsSpan(at + word.Drawn.Length)), Drawn = best.Text };
    }

    private static double Likeness(SeenWord word, FontTrials trials) => trials.Of([word]).Select(t => t.Likeness).DefaultIfEmpty(double.NegativeInfinity).Max();
}
