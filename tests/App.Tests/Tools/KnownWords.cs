using PrinterApp.Documents;
using PrinterApp.Documents.Reading;
using PrinterApp.Imaging;

namespace PrinterApp.App.Tests.Tools;

/// <summary>Finds the words that the test wrote on the page.</summary>
internal sealed class KnownWords(IReadOnlyList<PageWord> words) : ITextRecognizer
{
    public IReadOnlyList<PageWord> Words { get; set; } = words;

    public string? Installed { get; set; } = "en-US";

    /// <summary>What happens in the app during a reading.</summary>
    public Action? Meanwhile { get; set; }

    public int PagesRead { get; private set; }

    public int LongestSide => 2600;

    public string? Choose(string wanted) => Installed;

    public IReadOnlyList<PageWord> Read(PixelImage picture, string language, CancellationToken cancellation)
    {
        PagesRead++;
        Meanwhile?.Invoke();
        return Words;
    }
}
