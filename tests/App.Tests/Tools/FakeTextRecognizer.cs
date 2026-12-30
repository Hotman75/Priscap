using PrinterApp.Documents;
using PrinterApp.Documents.Reading;
using PrinterApp.Imaging;

namespace PrinterApp.App.Tests.Tools;

/// <summary>Finds the same word on every page.</summary>
public sealed class FakeTextRecognizer : ITextRecognizer
{
    public const string Word = "Bonjour";

    public string? Installed { get; set; } = "fr-FR";

    public bool Fails { get; set; }

    public bool FindsNothing { get; set; }

    public int PagesRead { get; private set; }

    public int LongestSide => 2600;

    public string? Choose(string wanted) => Installed;

    public IReadOnlyList<PageWord> Read(PixelImage picture, string language, CancellationToken cancellation)
    {
        if (Fails) throw new TextReadingException("No.");
        PagesRead++;
        return FindsNothing ? [] : [new(Word, new(0.1, 0.2), new(0.3, 0.2), new(0.1, 0.17))];
    }
}
