using System.Xml.Linq;
using PrinterApp.Documents;
using PrinterApp.Documents.Reading;
using PrinterApp.Export;
using PrinterApp.WebPages.Html;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages;

/// <summary>Makes a real web page from the pictures of a document: its texts can be changed, and it fits a phone.</summary>
public static class WebPageExporter
{
    /// <summary>All the pages go to one file, one under the other. Nothing is written when it fails.</summary>
    /// <param name="words">Those of each page, in reading order.</param>
    /// <param name="recognizer">Reads again the cells of a table where a text is seen and no word was given.</param>
    /// <param name="language">As given by <see cref="ITextRecognizer.Choose"/>.</param>
    /// <param name="output">Left open.</param>
    /// <param name="wording">In English when it is not given.</param>
    /// <exception cref="DocumentException">A page cannot be drawn.</exception>
    public static void Write(IOpenDocument document, IReadOnlyList<IReadOnlyList<PageWord>> words, ITextRecognizer recognizer, string language,
        TextDetails details, Stream output, WebPageWording? wording = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(recognizer);
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(output);
        if (words.Count != document.PageCount) throw new ArgumentException("There must be a list of words for each page.", nameof(words));

        var (styles, ids) = (new StyleSheet(), new ElementIds());
        List<XElement> pages = [];
        for (var i = 0; i < document.PageCount; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            var plan = PagePlan.Make(document, i, words[i], recognizer, language, showsPictures: true, cancellation);
            pages.Add(PageWriter.Write(plan, document.PageCount == 1, styles, ids, wording ?? WebPageWording.English, cancellation));
        }
        using var file = new MemoryStream();
        WebFile.Write(pages, styles, details, file);
        file.Position = 0;
        file.CopyTo(output);
    }
}
