using System.Globalization;
using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Documents;
using PrinterApp.Documents.Reading;
using PrinterApp.Export;
using PrinterApp.Export.Spreadsheets;
using PrinterApp.WebPages;

namespace PrinterApp.App.Work;

/// <summary>Turns pages into the content of files: one for a PDF, a text or a TIFF, one per page for other pictures.</summary>
/// <param name="words">What was read on each page. Null for a file that holds no text.</param>
/// <param name="details">For a file of text.</param>
/// <param name="recognizer">For a web page with its layout, or a spreadsheet.</param>
internal sealed class PageWriter(IOpenDocument pages, SaveOrder order, IReadOnlyList<IReadOnlyList<PageWord>>? words, TextDetails details, ITextRecognizer recognizer)
{
    private readonly bool _isPdf = order.Format is SaveFormat.Pdf or SaveFormat.SearchablePdf or SaveFormat.ArchivePdf;

    private readonly TextFormat? _text = TextOf(order.Format);

    private readonly SpreadsheetFormat? _spreadsheet = SpreadsheetOf(order.Format);

    public static string ExtensionOf(SaveFormat format) => format switch
    {
        SaveFormat.Pdf or SaveFormat.SearchablePdf or SaveFormat.ArchivePdf => ".pdf",
        SaveFormat.Word => ".docx",
        SaveFormat.OpenDocument => ".odt",
        SaveFormat.PlainText => ".txt",
        SaveFormat.Markdown => ".md",
        SaveFormat.WebPage or SaveFormat.WebLayout => ".html",
        SaveFormat.Epub => ".epub",
        SaveFormat.Slides => ".pptx",
        SaveFormat.Excel => ".xlsx",
        SaveFormat.OpenSpreadsheet => ".ods",
        SaveFormat.Csv => ".csv",
        SaveFormat.Jpeg => ".jpg",
        SaveFormat.Tiff => ".tif",
        SaveFormat.Svg => ".svg",
        _ => ".png",
    };

    public int Files => _isPdf || IsMadeOfText(order.Format) || order.Format == SaveFormat.Tiff ? 1 : pages.PageCount;

    /// <summary>False once a file could not be made as light as asked.</summary>
    public bool Fits { get; private set; } = true;

    public bool LosesPassword { get; private set; }

    /// <summary>Whether a file is worth nothing without the words of the pages.</summary>
    public static bool IsMadeOfText(SaveFormat format) => IsRebuilt(format) || TextOf(format) is not null;

    /// <summary>Whether the places of the words on the paper matter, and not only their order.</summary>
    public static bool IsRebuilt(SaveFormat format) => format == SaveFormat.WebLayout || SpreadsheetOf(format) is not null;

    /// <returns>Null for the formats that hold more than the text, or none.</returns>
    private static TextFormat? TextOf(SaveFormat format) => format switch
    {
        SaveFormat.Word => TextFormat.Word,
        SaveFormat.OpenDocument => TextFormat.OpenDocument,
        SaveFormat.PlainText => TextFormat.Plain,
        SaveFormat.Markdown => TextFormat.Markdown,
        SaveFormat.WebPage => TextFormat.WebPage,
        SaveFormat.Epub => TextFormat.Epub,
        SaveFormat.Slides => TextFormat.Slides,
        _ => null,
    };

    private static SpreadsheetFormat? SpreadsheetOf(SaveFormat format) => format switch
    {
        SaveFormat.Excel => SpreadsheetFormat.Excel,
        SaveFormat.OpenSpreadsheet => SpreadsheetFormat.OpenDocument,
        SaveFormat.Csv => SpreadsheetFormat.Csv,
        _ => null,
    };

    private IReadOnlyList<IReadOnlyList<PageWord>> Words => words ?? throw new InvalidOperationException("The pages were not read.");

    public void Write(int file, Stream output, CancellationToken cancellationToken)
    {
        if (_isPdf)
        {
            var settings = new PdfExportSettings(HealthReport.Same<PdfQuality>(order.Quality), order.MaximumBytes) { Words = words, IsArchive = order.Format == SaveFormat.ArchivePdf };
            var result = PdfExporter.Write(pages, settings, output, cancellationToken);
            (Fits, LosesPassword) = (result.Fits, result.LosesPassword);
            return;
        }
        if (IsMadeOfText(order.Format) || order.Format == SaveFormat.Tiff)
        {
            if (_text is { } format) TextExporter.Write(pages, Words, format, details, output, cancellationToken);
            else if (_spreadsheet is { } spreadsheet)
                SpreadsheetExporter.Write(SpreadsheetReader.Read(pages, Words, recognizer, details.Language, cancellationToken), spreadsheet, CultureInfo.CurrentCulture, output);
            else if (order.Format == SaveFormat.WebLayout)
                WebPageExporter.Write(pages, Words, recognizer, details.Language, details, output, WebPageWording.For(details.Language), cancellationToken);
            else PictureExporter.WriteTiff(pages, output, cancellationToken);
            LosesPassword = Enumerable.Range(0, pages.PageCount).Any(pages.IsProtected);
            return;
        }
        if (order.Format == SaveFormat.Jpeg) PictureExporter.WriteJpeg(pages, file, output, cancellationToken);
        else if (order.Format == SaveFormat.Svg) PictureExporter.WriteSvg(pages, file, output, cancellationToken);
        else PictureExporter.WritePng(pages, file, output, cancellationToken);
        LosesPassword |= pages.IsProtected(file);
    }
}
