using PrinterApp.Documents;
using PrinterApp.Documents.Reading;
using PrinterApp.Export.Texts;

namespace PrinterApp.Export;

/// <summary>Reads the text of a page as it is seen, turned, cropped and straightened.</summary>
public static class PageText
{
    /// <summary>In pixels per inch. More would take longer without reading better.</summary>
    private const int Resolution = 300;

    /// <param name="language">As given by <see cref="ITextRecognizer.Choose"/>.</param>
    /// <exception cref="DocumentException">The page cannot be drawn.</exception>
    /// <exception cref="TextReadingException"/>
    public static IReadOnlyList<PageWord> Read(IOpenDocument document, int page, ITextRecognizer recognizer, string language, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(recognizer);
        var size = document.GetPageSize(page);
        // One pixel less: sides are rounded.
        var highest = (int)((recognizer.LongestSide - 1) * 72 / Math.Max(size.Width, size.Height));
        var (picture, _) = PageDrawing.Draw(document, page, Math.Clamp(highest, 1, Resolution), cancellation);
        return WordLook.See(picture, recognizer.Read(picture, language, cancellation));
    }
}
