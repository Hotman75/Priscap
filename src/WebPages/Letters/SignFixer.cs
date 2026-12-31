namespace PrinterApp.WebPages.Letters;

/// <summary>
/// Corrects signs that are often read as letters: the euro after an amount, and the degree of a temperature or of "number".
/// Their place is not enough: the ink itself must look more like the sign than like what was read.
/// </summary>
internal static class SignFixer
{
    private const double LeastLikeness = 0.7, Clearly = 0.05;

    public static List<Segment> Fix(IReadOnlyList<Segment> segments, FontTrials trials) =>
        [.. segments.Select(s => Enumerable.Range(0, s.Words.Count).Any(i => FindSign(s.Words, i) is not null) ? new Segment(Fix(s.Words, trials)) : s)];

    private static SeenWord[] Fix(IReadOnlyList<SeenWord> words, FontTrials trials) =>
        [.. words.Select((w, i) => FindSign(words, i) is { } sign && IsClearly(w, sign, trials) ? Write(w, sign) : w)];

    /// <summary>Other signs may stand on both sides of what was read.</summary>
    private static SeenWord Write(SeenWord word, string sign)
    {
        var at = word.Text.IndexOf(word.Drawn, StringComparison.Ordinal);
        return word with { Text = string.Concat(word.Text.AsSpan(0, at), sign, word.Text.AsSpan(at + word.Drawn.Length)), Drawn = sign };
    }

    /// <returns>What the word may be instead. Null when it is not at such a place.</returns>
    private static string? FindSign(IReadOnlyList<SeenWord> words, int index)
    {
        return words[index].Drawn switch
        {
            "C" or "c" when index > 0 && char.IsAsciiDigit(words[index - 1].Text[^1]) => "€",
            "oc" or "oC" or "OC" when index > 0 && char.IsAsciiDigit(words[index - 1].Text[^1]) => "°C",
            "NO" or "No" when IsBeforeNumber() => "N°",
            "no" when IsBeforeNumber() => "n°",
            _ => null,
        };

        bool IsBeforeNumber() => index + 1 < words.Count && char.IsAsciiDigit(words[index + 1].Text[0]);
    }

    private static bool IsClearly(SeenWord word, string sign, FontTrials trials)
    {
        var (read, other) = (Likeness(word), Likeness(word with { Drawn = sign }));
        return other > LeastLikeness && other > read + Clearly;

        double Likeness(SeenWord w) => trials.Of([w]).Select(t => t.Likeness).DefaultIfEmpty(double.NegativeInfinity).Max();
    }
}
