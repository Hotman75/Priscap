using System.Globalization;
using System.Text;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Shapes;

/// <summary>Tells the strokes of letters taken for a shape from the shapes taken for a letter.</summary>
internal static class ReadShapes
{
    /// <summary>In CSS pixels, around what was read.</summary>
    private const double Margin = 4;

    /// <summary>In heights of a word: how far a shadow, or an accent, goes out of large letters.</summary>
    private const double LargeMargin = 0.25;

    /// <summary>In CSS pixels. A larger frame is not a box to tick.</summary>
    private const double LargestTick = 30;

    /// <summary>Large letters are neither a picture nor a frame. One shape may go over several words of a line.</summary>
    public static bool IsLetters(Shape shape, IReadOnlyList<SheetWord> words)
    {
        if (shape is Rule { IsUpright: false } || words.Any(w => IsTick(shape, w))) return false;
        var box = shape.Box;
        var over = words.Select(w => w.Box).Where(w => w.X < box.Right && w.Right > box.X && w.Y - MarginOf(w) <= box.Y && w.Bottom + MarginOf(w) >= box.Bottom).ToArray();
        return over.Length > 0 && Box.Around(over).Holds(box, over.Max(MarginOf));
    }

    private static double MarginOf(Box word) => Math.Max(Margin, LargeMargin * word.Height);

    /// <summary>An empty box to tick is often read as a letter alone.</summary>
    public static bool IsTick(Shape shape, SheetWord word) =>
        shape is Frame && shape.Box.Width < LargestTick && shape.Box.Holds(word.Box, Margin) && word.Box.Holds(shape.Box, Margin) && IsOneSign(word.Text);

    /// <summary>The dashes of a frame are often read as figures or as signs. A title written over that line goes out of it.</summary>
    public static bool IsDash(Shape shape, SheetWord word)
    {
        if (shape is not Frame { IsDashed: true } frame) return false;
        var margin = frame.Thickness + Margin;
        var (box, place) = (frame.Box, word.Box);
        return box.Holds(place, margin)
            && (place.Right < box.X + margin || place.X > box.Right - margin || place.Bottom < box.Y + margin || place.Y > box.Bottom - margin);
    }

    /// <summary>Some letters of Chinese, Japanese and Korean really are a square.</summary>
    private static bool IsOneSign(string text) =>
        new StringInfo(text).LengthInTextElements == 1 && Rune.GetRuneAt(text, 0) is var sign && Rune.GetUnicodeCategory(sign) != UnicodeCategory.OtherLetter;
}
