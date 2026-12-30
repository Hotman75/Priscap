using PrinterApp.Documents;
using PrinterApp.Documents.Pdf.Writing;
using PrinterApp.Imaging;

namespace PrinterApp.Export.Texts;

/// <summary>Adds to the words of a page what their picture shows, and that reading them does not say.</summary>
internal static class WordLook
{
    /// <summary>In heights of the line: how far before its text the dot of an item may stand.</summary>
    private const double Reach = 3.2;

    /// <summary>In heights of the line, left between the text and where the dot is looked for.</summary>
    private const double Apart = 0.12;

    public static IReadOnlyList<PageWord> See(PixelImage picture, IReadOnlyList<PageWord> words)
    {
        var isRightToLeft = TextDirection.IsRightToLeft(words.Select(w => w.Text));
        List<Box> boxes = [.. words.Select(w => Box.Of(w, picture))];
        return [.. words.Select((w, i) => w with { Stroke = StrokeOf(picture, boxes[i]), Dot = DotBefore(picture, boxes, i, FullTop(words, boxes, i), TextDirection.IsRightToLeft(w.Text, isRightToLeft)) })];
    }

    private static double? StrokeOf(PixelImage picture, Box box) =>
        PageInk.In(picture, box.Left, box.Top, box.Right, box.Bottom) is { } ink && StrokeWidth.Of(ink) is { } stroke ? stroke / picture.Width : null;

    /// <summary>Where the tall letters of a line would start: next to letters such as "nos", a dot goes higher than the line.</summary>
    private static double FullTop(IReadOnlyList<PageWord> words, List<Box> boxes, int at)
    {
        var first = boxes[at];
        var height = first.Bottom - first.Top;
        // All the words of a line have its height.
        var line = words.Skip(at).Where((_, i) => IsLevel(boxes[at + i])).Select(w => w.Text);
        return Math.Min(first.Top, first.Bottom - LetterSize.Full(string.Concat(line), height));

        bool IsLevel(Box box) => Math.Abs(box.Bottom - first.Bottom) < height / 4 && Math.Abs(box.Top - first.Top) < height / 4;
    }

    private static double? DotBefore(PixelImage picture, List<Box> boxes, int at, double top, bool isRightToLeft)
    {
        var word = boxes[at];
        var height = word.Bottom - top;
        var (from, to) = isRightToLeft
            ? (word.Right + height * Apart, word.Right + height * Reach)
            : (word.Left - height * Reach, word.Left - height * Apart);
        (from, to) = (Math.Max(0, from), Math.Min(picture.Width, to));
        // Up to the word before, that can be the cell of another column.
        foreach (var other in boxes.Where((b, i) => i != at && b.Right > from && b.Left < to && b.Bottom > top + height / 4 && b.Top < word.Bottom - height / 4))
            (from, to) = isRightToLeft ? (from, Math.Min(to, other.Left - height * Apart)) : (Math.Max(from, other.Right + height * Apart), to);
        // Between two words of a sentence, there is no room for a dot.
        if (to - from < height / 2) return null;
        // A dot is a small part of that space: none of it is left out as dust.
        if (PageInk.In(picture, from, top, to, word.Bottom, outliers: 0.001) is not { } ink || ListDot.In(ink) is not { } dot) return null;
        return (Math.Floor(from) + (isRightToLeft ? dot.End : dot.Start)) / picture.Width;
    }

    /// <summary>Upright, in pixels.</summary>
    private sealed record Box(double Left, double Top, double Right, double Bottom)
    {
        public static Box Of(PageWord word, PixelImage picture) => new(
            Math.Min(word.Start.X, word.End.X) * picture.Width, Math.Min(word.Top.Y, word.Top.Y + word.End.Y - word.Start.Y) * picture.Height,
            Math.Max(word.Start.X, word.End.X) * picture.Width, Math.Max(word.Start.Y, word.End.Y) * picture.Height);
    }
}
