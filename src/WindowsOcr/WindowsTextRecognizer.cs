using System.Runtime.InteropServices;
using PrinterApp.Documents;
using PrinterApp.Documents.Reading;
using PrinterApp.Imaging;
using Windows.Globalization;
using Windows.Media.Ocr;

namespace PrinterApp.WindowsOcr;

/// <summary>The text recognition that comes with Windows. It reads the languages that are installed there.</summary>
public sealed class WindowsTextRecognizer : ITextRecognizer
{
    public int LongestSide => (int)OcrEngine.MaxImageDimension;

    public string? Choose(string wanted)
    {
        try
        {
            return LanguageChoice.Pick(wanted, [.. OcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag)]);
        }
        catch (COMException)
        {
            // This part of Windows was removed.
            return null;
        }
    }

    public IReadOnlyList<PageWord> Read(PixelImage picture, string language, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(picture);
        ArgumentNullException.ThrowIfNull(language);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Math.Max(picture.Width, picture.Height), LongestSide, nameof(picture));
        cancellation.ThrowIfCancellationRequested();
        try
        {
            var engine = OcrEngine.TryCreateFromLanguage(new Language(language))
                ?? throw new TextReadingException($"Windows no longer reads this language: {language}.");
            using var bitmap = WindowsBitmap.From(picture);
            var result = engine.RecognizeAsync(bitmap).AsTask(cancellation).GetAwaiter().GetResult();
            return WordPlaces.Of(result, picture.Width, picture.Height, LanguageChoice.HasSpaces(language));
        }
        catch (Exception ex) when (ex is COMException or ArgumentException)
        {
            throw new TextReadingException("Windows could not read the text of a page.", ex);
        }
    }
}
