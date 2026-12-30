using PrinterApp.Documents;

namespace PrinterApp.TextEdit;

/// <summary>Where a word was read, in pixels of the page. The line may lean: these are the box of its start and its end.</summary>
internal readonly record struct WordBox(string Text, double Left, double Right, double Top, double Bottom, bool HasSpace)
{
    public double Height => Bottom - Top;

    public double Middle => (Top + Bottom) / 2;

    /// <summary>Null for a word that is not written from left to right along the page, or in letters that join: those cannot be written again.</summary>
    public static WordBox? From(PageWord word, int width, int height)
    {
        var (left, right) = (word.Start.X * width, word.End.X * width);
        var (foot, end, top) = (word.Start.Y * height, word.End.Y * height, word.Top.Y * height);
        if (right - left < 2 || foot - top < 4 || Math.Abs(end - foot) > (right - left) / 4 || !WritableText.IsWritable(word.Text)) return null;
        var lean = (end - foot) / 2;
        return new(word.Text, left, right, top + lean, foot + lean, word.IsFollowedBySpace);
    }
}
