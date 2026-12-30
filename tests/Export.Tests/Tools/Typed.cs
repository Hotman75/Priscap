using PrinterApp.Documents;

namespace PrinterApp.Export.Tests.Tools;

/// <summary>Words on an A4 page, as they are found on a scan: a letter is half as wide as its size.</summary>
internal sealed class Typed
{
    public static readonly PageSize Page = new(595, 842);

    private readonly List<PageWord> _words = [];

    public IReadOnlyList<PageWord> Words => _words;

    /// <param name="left">In points, as the foot and the size.</param>
    public Typed Line(string text, double left, double foot, double size = 11)
    {
        var (top, under) = Heights(text, size);
        foreach (var word in text.Split(' '))
        {
            var end = left + word.Length * size / 2;
            _words.Add(new(word, At(left, foot + under), At(end, foot + under), At(left, foot - top)));
            left = end + size * 0.3;
        }
        return this;
    }

    /// <summary>From right to left, one word after the other.</summary>
    public Typed LineFromRight(string text, double right, double foot, double size = 11)
    {
        var (top, under) = Heights(text, size);
        foreach (var word in text.Split(' '))
        {
            var start = right - word.Length * size / 2;
            _words.Add(new(word, At(start, foot + under), At(right, foot + under), At(start, foot - top)));
            right = start - size * 0.3;
        }
        return this;
    }

    /// <summary>The words of a line are all as high as the line.</summary>
    private static (double Top, double Under) Heights(string text, double size) =>
        (size * (text.Any(c => !"acegmnopqrsuvwxyz -.".Contains(c)) ? 0.72 : 0.52), text.Any("gjpqy".Contains) ? size * 0.21 : 0);

    private static PagePoint At(double x, double y) => new(x / Page.Width, y / Page.Height);
}
