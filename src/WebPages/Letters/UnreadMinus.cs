using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Shapes;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Letters;

/// <summary>An amount, and the stroke before it that was not read.</summary>
/// <param name="Place">Of both.</param>
internal sealed record DoubtfulAmount(Box Place, IReadOnlyList<SheetWord> Words);

/// <summary>Finds the short strokes that stand before a number and that reading left out. Without its minus, an amount says the opposite.</summary>
internal static class UnreadMinus
{
    /// <summary>In heights of the number.</summary>
    private const double Shortest = 0.2, Longest = 1.6, Thickest = 0.3, Highest = 0.2, Lowest = 0.8;

    /// <summary>In heights of the number: how far from it the stroke may be, and how far inside of its box when it was read with it.</summary>
    private const double Farthest = 1.5, Deepest = 0.6;

    /// <summary>How many times longer than thick.</summary>
    private const double Flat = 1.5;

    /// <summary>In CSS pixels, around a word. The box of a dash is as thin as its stroke.</summary>
    private const double Margin = 1.5;

    /// <summary>In heights of the number, between the parts of an amount.</summary>
    private const double Space = 0.6;

    /// <param name="ink">Without that of the shapes, two pixels for each CSS pixel.</param>
    public static IReadOnlyList<DoubtfulAmount> Find(Bits ink, IReadOnlyList<SheetWord> words)
    {
        // A minus often touches the figure after it.
        var around = ink.Copy();
        foreach (var word in words) ShapeEraser.Clear(around, word.Box, 0);
        Box[] pieces = [.. new Blobs(ink).All.Concat(new Blobs(around).All).Select(b => b.Box.Halved()).Distinct()];
        List<DoubtfulAmount> found = [];
        HashSet<SheetWord> taken = [];
        foreach (var stroke in pieces.Where(p => p.Width >= Flat * p.Height).OrderBy(p => p.X))
        {
            if (words.Where(w => IsBefore(stroke, w)).MinBy(w => w.Box.X) is not { } first || taken.Contains(first)) continue;
            if (words.Any(w => w != first && w.Box.Touches(Middle(stroke), Margin)) || IsPartOf(first.Box, stroke, pieces)) continue;
            var amount = Follow(first, words);
            taken.UnionWith(amount);
            found.Add(new(Box.Around([stroke, .. amount.Select(w => w.Box)]), amount));
        }
        return found;
    }

    /// <summary>Whether the same amount was read again, this time with its minus.</summary>
    public static bool IsRead(DoubtfulAmount amount, IReadOnlyList<SheetWord> read) =>
        Join(read) is [var sign, .. var rest] && WordFilter.IsMinus(sign) && rest == Join(amount.Words);

    private static Box Middle(Box box) => new(box.MiddleX, box.MiddleY, 0, 0);

    private static string Join(IEnumerable<SheetWord> words) => string.Concat(words.SelectMany(w => w.Text).Where(c => !char.IsWhiteSpace(c)));

    private static bool IsBefore(Box stroke, SheetWord word)
    {
        var (box, height) = (word.Box, word.Box.Height);
        return word.Dot is null && WordFilter.StartsAmount(word.Text)
            && stroke.Width >= Shortest * height && stroke.Width <= Longest * height && stroke.Height <= Thickest * height
            && stroke.MiddleY > box.Y + Highest * height && stroke.MiddleY < box.Y + Lowest * height
            && stroke.X < box.Right && box.X - stroke.Right < Farthest * height && stroke.Right - box.X < Deepest * height;
    }

    /// <summary>Inside of the box of a number, a stroke of a figure has the rest of it above or under itself.</summary>
    private static bool IsPartOf(Box word, Box stroke, Box[] pieces) =>
        stroke.Right > word.X + 1 && pieces.Any(p => p != stroke && p.Height > word.Height / 2 && p.Touches(word, 0) && p.X < stroke.Right && p.Right > stroke.X);

    /// <summary>The figures that go on after a space, and the currency.</summary>
    private static List<SheetWord> Follow(SheetWord first, IReadOnlyList<SheetWord> words)
    {
        List<SheetWord> amount = [first];
        while (words.FirstOrDefault(w => IsAfter(amount[^1].Box, w)) is { } next) amount.Add(next);
        return amount;
    }

    private static bool IsAfter(Box last, SheetWord word) =>
        word.Box.X > last.X && word.Box.X >= last.Right - 1 && word.Box.X - last.Right < Space * last.Height
        && word.Box.MiddleY > last.Y && word.Box.MiddleY < last.Bottom && WordFilter.StartsAmount(word.Text);
}
