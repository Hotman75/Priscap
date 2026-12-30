using System.Text.RegularExpressions;

namespace PrinterApp.TextEdit;

/// <summary>
/// Tells a centered title, or a date and a price written against the right margin, from the usual text. The other lines of
/// the page say it: when they do not, the start of the line stays in place.
/// </summary>
internal static partial class LineAlignment
{
    // All in heights of the word.
    private const double Apart = 1.3, Same = 0.35, Inset = 2.5, Wide = 12, Indent = 5, Near = 3.5;

    /// <summary>Words that follow each other, up to a wide gap: a line, or the cell of a table.</summary>
    /// <param name="Begin">Where its ink starts on the page, which may lean.</param>
    private sealed record Run(double Left, double Right, double Level, double Begin, string Text)
    {
        public double Middle => (Left + Right) / 2;
    }

    /// <param name="lean">Of the lines of the page, in pixels per pixel.</param>
    /// <returns>What stays in place, and where the words it was told from start on the page.</returns>
    public static (LineSide Side, double Begin) Find(IReadOnlyList<WordBox> words, WordBox target, double lean)
    {
        var high = target.Height;
        var runs = new List<Run>();
        foreach (var word in words.Select(w => Straighten(w, lean)).OrderBy(w => w.Left))
        {
            var before = runs.FindLastIndex(r => Math.Abs(r.Level - word.Level) < 0.4 * high && word.Left - r.Right < Apart * high);
            if (before < 0) runs.Add(word);
            else runs[before] = runs[before] with { Right = Math.Max(runs[before].Right, word.Right), Text = $"{runs[before].Text} {word.Text}" };
        }
        var at = Straighten(target, lean);
        var own = runs.First(r => Math.Abs(r.Level - at.Level) < 0.4 * high && r.Left <= at.Left && r.Right >= at.Right);
        var others = runs.Where(r => r != own && Math.Abs(r.Level - own.Level) >= 0.4 * high).ToList();
        if (others.Count == 0) return (LineSide.Start, own.Begin);

        var (starts, ends) = (others.Count(r => IsSame(r.Left, own.Left)), others.Count(r => IsSame(r.Right, own.Right)));
        // Amounts as wide as each other line up on both sides: they are read from the right.
        var isEnd = ends > starts || (ends > 0 && ends == starts && Amount().IsMatch(own.Text));
        if (isEnd && (ends > 1 || own.Right >= others.Max(r => r.Right) - Same * high) && !IsIndented() && !IsInBlock()) return (LineSide.End, own.Begin);

        var isAlone = runs.Count - others.Count == 1;
        var (left, right) = (others.Min(r => r.Left), others.Max(r => r.Right));
        var isCentered = IsSame(own.Middle, (left + right) / 2) && Math.Abs(own.Left - left) > Inset * high;
        return (isAlone && starts == 0 && ends == 0 && isCentered ? LineSide.Middle : LineSide.Start, own.Begin);

        bool IsSame(double a, double b) => Math.Abs(a - b) < Same * high;

        // The first line of a paragraph whose lines all end at the margin.
        bool IsIndented() => own.Right - own.Left > Wide * high
            && others.Exists(r => IsSame(r.Right, own.Right) && Math.Abs(r.Left - own.Left) < Indent * high);

        // The line above or below starts at the same place and ends elsewhere, as in an address.
        bool IsInBlock() => others.Exists(r => Math.Abs(r.Level - own.Level) < Near * high && IsSame(r.Left, own.Left) && !IsSame(r.Right, own.Right));
    }

    /// <summary>Where the word would be on a sheet laid straight.</summary>
    private static Run Straighten(WordBox word, double lean) =>
        new(word.Left + lean * word.Middle, word.Right + lean * word.Middle, word.Middle - lean * (word.Left + word.Right) / 2, word.Left, word.Text);

    [GeneratedRegex(@"^[-+]?\p{Sc}?\s?\d[\d\s.,'’]*[.,]\d{2}\s?(\p{Sc}|%|[A-Z]{3})?$")]
    private static partial Regex Amount();
}
