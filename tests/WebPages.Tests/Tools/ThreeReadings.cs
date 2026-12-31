using PrinterApp.Documents;
using PrinterApp.Documents.Reading;
using PrinterApp.Imaging;
using PrinterApp.WebPages.Letters;

namespace PrinterApp.WebPages.Tests.Tools;

/// <summary>Reads the copies of a text that stand side by side, each as it is told to. Empty for a copy that is not read.</summary>
internal sealed class ThreeReadings(params string[] texts) : ITextRecognizer
{
    /// <summary>In pixels of the text: what is left around it.</summary>
    private const double Around = 12;

    private PixelImage? _last;

    public int Calls { get; private set; }

    public int LongestSide => 10_000;

    public string? Choose(string wanted) => wanted;

    public IReadOnlyList<PageWord> Read(PixelImage picture, string language, CancellationToken cancellation)
    {
        (_last, Calls) = (picture, Calls + 1);
        var single = SingleWidth(picture);
        return [.. texts.Select((text, i) =>
        {
            var zoom = VariedCopies.Zooms[i];
            var left = VariedCopies.Space * (i + 1) + single * VariedCopies.Zooms.Take(i).Sum() + Around * zoom;
            var (start, end) = (left / picture.Width, (left + (single - 2 * Around) * zoom) / picture.Width);
            return new PageWord(text, new(start, 0.6), new(end, 0.6), new(start, 0.4));
        }).Where(w => w.Text.Length > 0)];
    }

    /// <summary>How wide the text is in each copy of the last picture.</summary>
    public IReadOnlyList<int> InkWidths()
    {
        var picture = _last!;
        var single = SingleWidth(picture);
        return [.. VariedCopies.Zooms.Select((zoom, i) =>
        {
            var start = (int)(VariedCopies.Space * (i + 1) + single * VariedCopies.Zooms.Take(i).Sum());
            int[] inked = [.. Enumerable.Range(start, (int)(single * zoom)).Where(x => Enumerable.Range(0, picture.Height).Any(y => picture.Line(y)[x * 3] < 128))];
            return inked[^1] - inked[0] + 1;
        })];
    }

    private static double SingleWidth(PixelImage picture) => (picture.Width - VariedCopies.Space * 4.0) / VariedCopies.Zooms.Sum();
}
