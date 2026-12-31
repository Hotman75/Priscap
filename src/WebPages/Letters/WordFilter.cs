using System.Globalization;
using System.Text;

namespace PrinterApp.WebPages.Letters;

/// <summary>Sorts the words of a line: the signs alone go with their neighbor, or are left out when they are only noise.</summary>
internal static class WordFilter
{
    /// <summary>In heights of the line. Closer, a sign belongs to the word next to it. The dot of a list stands farther.</summary>
    private const double Close = 1.5, CloseToDot = 2.5;

    /// <summary>In heights of the line, from its foot.</summary>
    private const double Raised = 0.25;

    private const string Dots = "•·‣▪●○", Dashes = "*-–—", Minuses = "-–—−", Opening = "([{«“¿¡", Noise = ".,'`´·:;_~^|¦°\"";

    /// <param name="line">In reading order.</param>
    public static IReadOnlyList<SeenWord> Join(IReadOnlyList<SeenWord> line)
    {
        List<SeenWord> words = [];
        // From the end: a sign alone goes with the word after it, once that word is known.
        for (var i = line.Count - 1; i >= 0; i--)
        {
            var (word, next) = (line[i], words.Count > 0 ? words[0] : null);
            var before = i > 0 ? line[i - 1] : null;
            if (IsWord(word.Text)) words.Insert(0, word);
            else if (next is not null && (IsDotOf(word, next) || IsRaisedDot(word, next)) && (before is null || Gap(before, word) > Close)) words[0] = next with { Dot = next.Dot ?? word.Box.X, Sign = IsNoise(word.Text) ? "•" : word.Text };
            else if (next is not null && GoesBefore(word, next) && (before is null || Gap(word, next) <= Gap(before, word))) words[0] = Append(word, next) with { Dot = word.Dot ?? next.Dot, Sign = next.Sign };
            else if (before is not null && AreClose(before, word)) line = [.. line.Take(i - 1), Append(before, word), .. line.Skip(i + 1)];
            else if (IsNoise(word.Text)) continue;
            else if (next is not null && AreClose(word, next)) words[0] = Append(word, next) with { Dot = word.Dot, Sign = word.Sign };
            else words.Insert(0, word);
        }
        return words;
    }

    /// <summary>Whether the first one is the dot, or the dash, of an item that starts with the second one.</summary>
    public static bool IsDotOf(SeenWord sign, SeenWord word) =>
        sign.Text.Length == 1 && (Dots + Dashes).Contains(sign.Text[0], StringComparison.Ordinal) && Equals(sign.Zone, word.Zone) && Gap(sign, word) < CloseToDot
        && !IsMinusOf(sign, word);

    /// <summary>The dot of a list is sometimes read as a full stop. It stands higher than one.</summary>
    private static bool IsRaisedDot(SeenWord sign, SeenWord word) =>
        sign.Text is "." or "·" && Equals(sign.Zone, word.Zone) && Gap(sign, word) < CloseToDot && word.Ink.Box.Bottom - sign.Ink.Box.MiddleY > Raised * word.Height;

    /// <summary>A dash before an amount takes it away: it is never the dot of a list.</summary>
    private static bool IsMinusOf(SeenWord sign, SeenWord word) =>
        sign.Text.Length == 1 && IsMinus(sign.Text[0]) && StartsAmount(word.Text);

    public static bool IsMinus(char sign) => Minuses.Contains(sign, StringComparison.Ordinal);

    /// <summary>Whether a text starts with a figure, or with a currency.</summary>
    public static bool StartsAmount(string text) =>
        text.Length > 0 && Rune.GetRuneAt(text, 0) is var first && (Rune.IsDigit(first) || Rune.GetUnicodeCategory(first) == UnicodeCategory.CurrencySymbol);

    /// <summary>A sign that says something of the word after it, and nothing of the one before.</summary>
    private static bool GoesBefore(SeenWord sign, SeenWord word) =>
        AreClose(sign, word) && (IsMinusOf(sign, word) || sign.Text.All(c => Opening.Contains(c, StringComparison.Ordinal)));

    /// <summary>In heights of the line.</summary>
    public static double Gap(SeenWord a, SeenWord b) => Gap(a.Box, b.Box) / Math.Max(9, Math.Max(a.Height, b.Height));

    private static double Gap(Box a, Box b) => Math.Max(a.X, b.X) - Math.Min(a.Right, b.Right);

    private static bool AreClose(SeenWord a, SeenWord b) => Equals(a.Zone, b.Zone) && Gap(a, b) < Close;

    private static SeenWord Append(SeenWord word, SeenWord next)
    {
        // Reading often sets apart a sign that touches its word.
        var space = word.IsFollowedBySpace && Gap(word.Box, next.Box) > 2.5 ? " " : "";
        var main = IsWord(word.Text) ? word : next;
        return main with { Text = word.Text + space + next.Text, Box = Box.Around([word.Box, next.Box]), IsFollowedBySpace = next.IsFollowedBySpace };
    }

    public static bool IsWord(string text) =>
        text.EnumerateRunes().Any(r => Rune.IsLetterOrDigit(r) || Rune.GetUnicodeCategory(r) == UnicodeCategory.CurrencySymbol || r.Value is '%' or '&');

    private static bool IsNoise(string text) => text.All(c => Noise.Contains(c, StringComparison.Ordinal));
}
