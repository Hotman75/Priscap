using System.Globalization;

namespace PrinterApp.Export.Spreadsheets;

/// <summary>Writes the cells of pages as a spreadsheet, where the amounts are numbers to count with.</summary>
public static class SpreadsheetExporter
{
    /// <param name="culture">For a CSV, which has no way to say how its numbers are written.</param>
    /// <param name="output">Left open.</param>
    /// <exception cref="IOException">The output cannot be written.</exception>
    public static void Write(IReadOnlyList<SpreadsheetPage> pages, SpreadsheetFormat format, CultureInfo culture, Stream output)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfZero(pages.Count, nameof(pages));
        var read = ReadCell.Of(pages);
        // Made apart: such a file is written in several goes, and a drive may stop in the middle.
        using var file = new MemoryStream();
        switch (format)
        {
            case SpreadsheetFormat.Excel: ExcelFile.Write(read, file); break;
            case SpreadsheetFormat.OpenDocument: OpenDocumentSheets.Write(read, file); break;
            case SpreadsheetFormat.Csv: CsvFile.Write(read, culture, file); break;
            default: throw new ArgumentOutOfRangeException(nameof(format));
        }
        file.WriteTo(output);
    }
}
