using System.Text;
using PrinterApp.Documents;
using Windows.Media.Ocr;

namespace PrinterApp.WindowsOcr;

/// <summary>Places on the page the words that were read.</summary>
internal static class WordPlaces
{
    /// <param name="width">Of the picture, in pixels.</param>
    /// <param name="height">Of the picture, in pixels.</param>
    public static IReadOnlyList<PageWord> Of(OcrResult result, int width, int height, bool hasSpaces)
    {
        var turn = new PictureTurn(result.TextAngle ?? 0, width, height);
        List<PageWord> words = [];
        foreach (var line in result.Lines)
        {
            // The box of a word follows its letters: those of the line give all its words the same height.
            var top = line.Words.Min(w => w.BoundingRect.Top);
            var foot = line.Words.Max(w => w.BoundingRect.Bottom);
            for (var i = 0; i < line.Words.Count; i++)
            {
                var (text, box) = (line.Words[i].Text, line.Words[i].BoundingRect);
                words.Add(new(text, turn.Back(box.Left, foot), turn.Back(box.Right, foot), turn.Back(box.Left, top),
                    hasSpaces || i == line.Words.Count - 1 || IsSpaced(text, line.Words[i + 1].Text)));
            }
        }
        return words;
    }

    /// <summary>A foreign sentence keeps its spaces in the middle of a text written without them.</summary>
    internal static bool IsSpaced(string word, string next) => IsForeign(word.EnumerateRunes().LastOrDefault()) && IsForeign(next.EnumerateRunes().FirstOrDefault());

    /// <summary>Below the first of the Chinese and Japanese signs.</summary>
    private static bool IsForeign(Rune sign) => sign.Value < 0x2E80;
}
