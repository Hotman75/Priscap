using PrinterApp.Imaging;

namespace PrinterApp.Documents.Reading;

/// <summary>Reads the text of a picture, on this computer.</summary>
public interface ITextRecognizer
{
    /// <summary>In pixels. A picture with a longer side is refused.</summary>
    int LongestSide { get; }

    /// <param name="wanted">For instance "fr".</param>
    /// <returns>The language that will be read: the one wanted, or else another one. Null when none can be.</returns>
    string? Choose(string wanted);

    /// <param name="language">As given by <see cref="Choose"/>.</param>
    /// <returns>The words, in reading order.</returns>
    /// <exception cref="TextReadingException"/>
    IReadOnlyList<PageWord> Read(PixelImage picture, string language, CancellationToken cancellation);
}
