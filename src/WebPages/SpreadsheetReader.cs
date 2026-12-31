using PrinterApp.Documents;
using PrinterApp.Documents.Reading;
using PrinterApp.Export.Spreadsheets;
using PrinterApp.WebPages.Grids;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages;

/// <summary>Finds the cells of a spreadsheet in the pictures of a document: its tables, and the texts around them.</summary>
public static class SpreadsheetReader
{
    /// <summary>A sheet for each page.</summary>
    /// <param name="words">Those of each page, in reading order.</param>
    /// <param name="recognizer">Reads again the cells where a text is seen and no word was given.</param>
    /// <param name="language">As given by <see cref="ITextRecognizer.Choose"/>.</param>
    /// <exception cref="DocumentException">A page cannot be drawn.</exception>
    public static IReadOnlyList<SpreadsheetPage> Read(IOpenDocument document, IReadOnlyList<IReadOnlyList<PageWord>> words, ITextRecognizer recognizer, string language, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(recognizer);
        ArgumentNullException.ThrowIfNull(language);
        if (words.Count != document.PageCount) throw new ArgumentException("There must be a list of words for each page.", nameof(words));

        List<SpreadsheetPage> pages = [];
        for (var i = 0; i < document.PageCount; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            pages.Add(GridBuilder.Build(PagePlan.Make(document, i, words[i], recognizer, language, showsPictures: false, cancellation)));
        }
        return pages;
    }
}
