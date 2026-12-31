using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Shapes;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Letters;

/// <summary>
/// Finds the words that are only a part of a longer one, whose other letters are in a picture: a signature that crosses a name leaves a few of them.
/// The picture shows them all: written too, they would look like a word.
/// </summary>
internal static class CutWords
{
    /// <summary>In heights of the word: farther is the space between two words.</summary>
    private const double Near = 0.3;

    /// <summary>In heights of the word. Wider, a letter may be missing before it.</summary>
    private const double Space = 0.6;

    /// <summary>The part of the height of a word that its next letter covers. A line that only goes by covers less.</summary>
    private const double Tall = 0.4;

    /// <param name="ink">Without that of the shapes, two pixels for each CSS pixel.</param>
    /// <returns>The other words, and the pictures, which hold all of the letters taken away.</returns>
    public static (IReadOnlyList<SheetWord> Words, IReadOnlyList<Photo> Pictures) Join(IReadOnlyList<SheetWord> words, IReadOnlyList<Photo> pictures, Bits ink)
    {
        Photo[] wider = [.. pictures];
        List<SheetWord> whole = [];
        foreach (var word in words)
        {
            var (box, near) = (word.Box, Near * word.Box.Height);
            Box[] others = [.. words.Where(w => w != word && w.Box.Touches(box, near)).Select(w => w.Box)];
            List<Box> open = [];
            if (!IsStart(word)) open.Add(box with { X = box.X - near, Width = near });
            if (!words.Any(w => IsStart(w) && IsNext(box, w.Box))) open.Add(box with { X = box.Right, Width = near });
            var index = Array.FindIndex(wider, p => p.Box.Touches(box, near) && open.Exists(side => GoesOn(ink, side, p.Box, others)));
            if (index < 0) whole.Add(word);
            else wider[index] = wider[index] with { Box = Box.Around([wider[index].Box, box]) };
        }
        return (whole, wider);
    }

    /// <summary>Nothing of a word is missing before its capital letter. One that has no other letters may stand anywhere in it.</summary>
    private static bool IsStart(SheetWord word) => word.Text.Length > 0 && char.IsUpper(word.Text[0]) && word.Text.Any(char.IsLower);

    /// <summary>Whether only a space stands between two words.</summary>
    private static bool IsNext(Box word, Box next) =>
        next.X >= word.Right && next.X - word.Right < Space * word.Height && next.MiddleY > word.Y && next.MiddleY < word.Bottom;

    /// <param name="side">Of a word.</param>
    private static bool GoesOn(Bits ink, Box side, Box picture, Box[] others)
    {
        var (fine, count) = (side.Doubled(), 0);
        for (var y = Math.Max(0, (int)fine.Y); y < Math.Min(ink.Height, fine.Bottom); y++)
        {
            for (var x = Math.Max(0, (int)Math.Ceiling(fine.X)); x < Math.Min(ink.Width, fine.Right); x++)
            {
                var place = new Box(x / 2.0, y / 2.0, 0, 0);
                if (!ink[x, y] || !picture.HoldsMiddleOf(place) || others.Any(o => o.HoldsMiddleOf(place))) continue;
                count++;
                break;
            }
        }
        return count >= Tall * fine.Height;
    }
}
