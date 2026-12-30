using System.Text;
using PrinterApp.Documents;
using PrinterApp.Documents.Pdf.Writing;

namespace PrinterApp.Export.Texts;

/// <summary>Puts the words of a page back on their lines.</summary>
internal static class TextLines
{
    /// <param name="words">In the order they are read.</param>
    public static List<TextLine> Of(IReadOnlyList<PageWord> words, PageSize page)
    {
        var placed = Straight([.. words.Where(w => !string.IsNullOrWhiteSpace(w.Text)).SelectMany(WithDot).Select(w => Placed.From(w, page))], page.Width);
        var isRightToLeft = TextDirection.IsRightToLeft(placed.Select(w => w.Word.Text));
        List<TextLine> lines = [];
        List<List<Placed>> parts = [];
        foreach (var word in placed)
        {
            var previous = parts.Count > 0 ? parts[^1][^1] : null;
            var step = previous is null ? Step.Line : previous.To(word, isRightToLeft);
            if (step == Step.Line && parts.Count > 0)
            {
                lines.Add(Join(parts, page, isRightToLeft));
                parts = [];
            }
            if (step == Step.Word) parts[^1].Add(word);
            else parts.Add([word]);
        }
        if (parts.Count > 0) lines.Add(Join(parts, page, isRightToLeft));
        return lines;
    }

    /// <summary>What goes between two pieces of text that follow each other on two lines.</summary>
    public static string Between(string text, string next)
    {
        var (last, first) = (text.EnumerateRunes().LastOrDefault(), next.EnumerateRunes().FirstOrDefault());
        if (IsUnspaced(last) && IsUnspaced(first)) return "";
        // A word cut at the end of a line keeps its hyphen: nothing tells it from a compound one.
        var isCut = last.Value == '-' && text.Length > 1 && char.IsLetter(text[^2]) && Rune.IsLower(first);
        return isCut ? "" : " ";
    }

    /// <summary>Chinese and Japanese signs follow each other without spaces. Korean ones do not.</summary>
    private static bool IsUnspaced(Rune sign) => sign.Value >= 0x2E80 && sign.Value is not (>= 0x3130 and <= 0x318F or >= 0xA960 and <= 0xA97F or >= 0xAC00 and <= 0xD7FF);

    /// <summary>On a page that leans, the end of a row would stand at the height of the next one. The middle of the page stays where it is.</summary>
    private static List<Placed> Straight(List<Placed> words, double width)
    {
        List<double> slopes = [.. words.Where(w => w.Right - w.Left > w.Height * 2).Select(w => w.Slope).Order()];
        if (slopes.Count == 0) return words;
        var slope = slopes[slopes.Count / 2];
        return [.. words.Select(w => w with { Foot = w.Foot - slope * ((w.Left + w.Right) / 2 - width / 2) })];
    }

    private static TextLine Join(List<List<Placed>> parts, PageSize page, bool isRightToLeft)
    {
        double Lead(Placed w) => isRightToLeft ? page.Width - w.Right : w.Left;
        double Trail(Placed w) => isRightToLeft ? page.Width - w.Left : w.Right;
        List<Placed> all = [.. parts.SelectMany(p => p)];
        List<string> texts = [.. parts.Select(Write)];
        var height = all.Max(w => w.Height);
        var (size, under) = LetterSize.Of(string.Concat(texts), height);
        return new([.. parts.Select((p, i) => new TextPart(texts[i], p.Min(Lead)) { Stroke = StrokeOf(p) * page.Width })], all.Min(Lead), all.Max(Trail), all.Average(w => w.Foot) - under, size, all[0].Right - all[0].Left, isRightToLeft);
    }

    /// <summary>The dot of an item becomes a word of its line.</summary>
    private static IEnumerable<PageWord> WithDot(PageWord word)
    {
        if (word.Dot is not { } dot) return [word];
        var slope = word.End.X == word.Start.X ? 0 : (word.End.Y - word.Start.Y) / (word.End.X - word.Start.X);
        var isAfter = dot > Math.Max(word.Start.X, word.End.X);
        var edge = isAfter ? Math.Max(word.Start.X, word.End.X) : Math.Min(word.Start.X, word.End.X);
        // It goes to the text, whatever the space between them: they are not two cells.
        PagePoint At(double x) => new(x, word.Start.Y + slope * (x - word.Start.X));
        var (start, end) = isAfter ? (At(edge), At(dot)) : (At(dot), At(edge));
        return [new(Dot, start, end, new(start.X + word.Top.X - word.Start.X, start.Y + word.Top.Y - word.Start.Y)), word];
    }

    /// <summary>The usual one, long words counting more.</summary>
    private static double? StrokeOf(List<Placed> words)
    {
        List<double> strokes = [.. words.Where(w => w.Word.Stroke is not null).SelectMany(w => Enumerable.Repeat(w.Word.Stroke!.Value, w.Word.Text.Length)).Order()];
        return strokes.Count == 0 ? null : strokes[strokes.Count / 2];
    }

    private static string Write(List<Placed> words)
    {
        var text = new StringBuilder();
        for (var i = 0; i < words.Count; i++)
        {
            text.Append(words[i].Word.Text);
            if (i < words.Count - 1 && words[i].Word.IsFollowedBySpace) text.Append(' ');
        }
        return text.ToString();
    }

    private const string Dot = "•";

    private enum Step { Word, Part, Line }

    private sealed record Placed(PageWord Word, double Left, double Right, double Foot, double Height, double Slope)
    {
        /// <summary>Wider than any space between two words, justified text included.</summary>
        private const double PartGap = 2.2;

        public static Placed From(PageWord word, PageSize page)
        {
            var (start, end) = (word.Start.X * page.Width, word.End.X * page.Width);
            var (foot, top) = (word.Start.Y * page.Height, word.Top.Y * page.Height);
            var across = (word.Top.X - word.Start.X) * page.Width;
            return new(word, Math.Min(start, end), Math.Max(start, end), (foot + word.End.Y * page.Height) / 2, Math.Max(1, Math.Sqrt(across * across + (foot - top) * (foot - top))),
                end == start ? 0 : (word.End.Y * page.Height - foot) / (end - start));
        }

        public Step To(Placed next, bool isRightToLeft)
        {
            var height = Math.Max(Height, next.Height);
            if (Math.Abs(next.Foot - Foot) > height / 2) return Step.Line;
            var ahead = isRightToLeft ? Left - next.Right : next.Left - Right;
            // A number or a foreign name inside of a line goes the other way.
            var gap = Math.Max(ahead, isRightToLeft ? next.Left - Right : double.NegativeInfinity);
            if (gap < -height) return Step.Line;
            // A dot belongs to the text after it: how far that text stands tells whether it is another cell.
            if (next.Word.Text == Dot) gap += next.Right - next.Left;
            return gap > height * PartGap ? Step.Part : Step.Word;
        }
    }
}
