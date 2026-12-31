using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using PrinterApp.Export.Spreadsheets;

namespace PrinterApp.Export.Tests;

public sealed class SpreadsheetTests
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Table = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";
    private static readonly XNamespace Office = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
    private static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR"), American = CultureInfo.GetCultureInfo("en-US");

    private static byte[] Write(SpreadsheetFormat format, CultureInfo culture, params SpreadsheetPage[] pages)
    {
        var file = new MemoryStream();
        SpreadsheetExporter.Write(pages, format, culture, file);
        Assert.True(file.CanWrite);
        return file.ToArray();
    }

    private static SpreadsheetPage Page(params string[][] rows) => new([.. rows.Select(r => r.Select(t => t.Length > 0 ? new SpreadsheetCell(t) : null).ToArray())]);

    private static XElement Part(byte[] file, string name)
    {
        using var zip = new ZipArchive(new MemoryStream(file));
        using var part = zip.GetEntry(name)!.Open();
        return XDocument.Load(part).Root!;
    }

    private static XElement CellAt(byte[] file, string place, int sheet = 1) =>
        Part(file, $"xl/worksheets/sheet{sheet}.xml").Descendants(Main + "c").Single(c => c.Attribute("r")!.Value == place);

    private static XElement StyleOf(byte[] file, XElement cell) =>
        Part(file, "xl/styles.xml").Element(Main + "cellXfs")!.Elements().ElementAt((int)cell.Attribute("s")!);

    private static string FormatOf(byte[] file, XElement cell) =>
        Part(file, "xl/styles.xml").Descendants(Main + "numFmt").Single(f => f.Attribute("numFmtId")!.Value == StyleOf(file, cell).Attribute("numFmtId")!.Value).Attribute("formatCode")!.Value;

    private static string Csv(CultureInfo culture, params SpreadsheetPage[] pages) => Encoding.UTF8.GetString(Write(SpreadsheetFormat.Csv, culture, pages))[1..];

    [Fact]
    public void An_amount_is_a_number_that_still_looks_as_on_the_paper()
    {
        var file = Write(SpreadsheetFormat.Excel, French, Page(["Oak shelf", "1 085,50 €", "-20 %"]));

        var amount = CellAt(file, "B1");
        Assert.Equal("1085.50", amount.Value);
        Assert.Null(amount.Attribute("t"));
        Assert.Equal("#,##0.00\" €\"", FormatOf(file, amount));
        Assert.Equal("right", StyleOf(file, amount).Element(Main + "alignment")!.Attribute("horizontal")!.Value);
        Assert.Equal("-0.2", CellAt(file, "C1").Value.TrimEnd('0'));
        Assert.Equal("0%", FormatOf(file, CellAt(file, "C1")));
        Assert.Equal("inlineStr", CellAt(file, "A1").Attribute("t")!.Value);
    }

    [Fact]
    public void A_text_that_looks_like_a_formula_stays_a_text()
    {
        var page = Page(["=1+1", "@SUM(A1)", "-2+cmd|x", "-5"]);

        Assert.Equal(("inlineStr", "=1+1"), (CellAt(Write(SpreadsheetFormat.Excel, French, page), "A1").Attribute("t")!.Value, CellAt(Write(SpreadsheetFormat.Excel, French, page), "A1").Value));
        Assert.Equal("'=1+1,'@SUM(A1),'-2+cmd|x,-5\r\n", Csv(American, page));
    }

    [Fact]
    public void What_could_not_be_read_is_never_a_number_and_shows()
    {
        var file = Write(SpreadsheetFormat.Excel, French, new SpreadsheetPage([[new("", IsDoubtful: true), new("12", IsDoubtful: true), new("12")]]));

        Assert.Equal("?", CellAt(file, "A1").Value);
        Assert.Equal(("inlineStr", "12 ?"), (CellAt(file, "B1").Attribute("t")!.Value, CellAt(file, "B1").Value));
        Assert.Equal(["2", "2", "0"], new[] { "A1", "B1", "C1" }.Select(p => StyleOf(file, CellAt(file, p)).Attribute("fillId")!.Value));
    }

    [Theory]
    [InlineData("+33 6 12 34 56 78")]
    [InlineData("- see below")]
    [InlineData("\t=1+1")]
    [InlineData("\u200B=1+1")]
    [InlineData("\uFF1D1+1")]
    public void A_CSV_never_starts_a_text_as_a_formula(string text) => Assert.StartsWith("'", Csv(French, Page([text])), StringComparison.Ordinal);

    [Fact]
    public void There_is_a_sheet_for_each_page_and_a_page_without_text_is_empty()
    {
        SpreadsheetPage[] pages = [Page(["One"]), new([]), new([[new("Three")]], IsRightToLeft: true)];
        var file = Write(SpreadsheetFormat.Excel, French, pages);

        Assert.Equal(["Page 1", "Page 2", "Page 3"], Part(file, "xl/workbook.xml").Descendants(Main + "sheet").Select(s => s.Attribute("name")!.Value));
        Assert.Empty(Part(file, "xl/worksheets/sheet2.xml").Descendants(Main + "c"));
        Assert.Equal("Three", CellAt(file, "A1", 3).Value);
        Assert.Equal("1", Part(file, "xl/worksheets/sheet3.xml").Descendants(Main + "sheetView").Single().Attribute("rightToLeft")!.Value);
        Assert.Equal(3, Part(Write(SpreadsheetFormat.OpenDocument, French, pages), "content.xml").Descendants(Table + "table").Count());
        Assert.Equal("One\r\n\r\n\r\nThree\r\n", Csv(French, pages));
    }

    [Fact]
    public void The_columns_after_the_last_letter_have_two()
    {
        var file = Write(SpreadsheetFormat.Excel, French, Page([.. Enumerable.Range(0, 28).Select(i => $"n{i}")]));

        Assert.Equal(("n25", "n26", "n27"), (CellAt(file, "Z1").Value, CellAt(file, "AA1").Value, CellAt(file, "AB1").Value));
    }

    [Fact]
    public void An_OpenDocument_says_its_kind_first_and_fits_the_width_of_the_paper()
    {
        var file = Write(SpreadsheetFormat.OpenDocument, French, Page(["Total", "12,50 €"]));

        using (var zip = new ZipArchive(new MemoryStream(file)))
        {
            Assert.Equal("mimetype", zip.Entries[0].FullName);
            Assert.Equal(zip.Entries[0].Length, zip.Entries[0].CompressedLength);
        }
        Assert.Equal("application/vnd.oasis.opendocument.spreadsheet", Encoding.ASCII.GetString(file, 38, 46));
        var amount = Part(file, "content.xml").Descendants(Table + "table-cell").Single(c => c.Attribute(Office + "value") is not null);
        Assert.Equal(("12.50", "12,50 €"), (amount.Attribute(Office + "value")!.Value, amount.Value));
        Assert.Equal("1", Part(file, "styles.xml").Descendants(Style + "page-layout-properties").Single().Attribute(Style + "scale-to-X")!.Value);
        var master = Part(file, "styles.xml").Descendants(Style + "master-page").Single().Attribute(Style + "name")!.Value;
        Assert.Contains(Part(file, "content.xml").Descendants(Style + "style"), s => s.Attribute(Style + "master-page-name")?.Value == master);
    }

    [Fact]
    public void A_CSV_is_written_as_the_spreadsheets_of_the_country_expect()
    {
        var page = Page(["Oak; \"light\"", "", "1 085,50 €", "20 %"]);

        Assert.Equal("\"Oak; \"\"light\"\"\";;1085,50;20%\r\n", Csv(French, page));
        Assert.Equal("\"Oak; \"\"light\"\"\",,1085.50,20%\r\n", Csv(American, page));
        Assert.Equal("Oak;12.50\r\n", Csv(CultureInfo.GetCultureInfo("de-CH"), Page(["Oak", "12.50"])));
        Assert.Equal([0xEF, 0xBB, 0xBF], Write(SpreadsheetFormat.Csv, French, page)[..3]);
    }

    [Fact]
    public void A_text_alone_on_its_row_does_not_widen_its_column()
    {
        var page = Page([new string('a', 60)], ["Item", "Price"]);

        Assert.Equal([ReadPage.Narrowest, ReadPage.Narrowest], ReadCell.Of([page])[0].Widths);
    }

    [Fact]
    public void A_number_alone_on_its_row_has_the_room_to_show() =>
        Assert.True(ReadCell.Of([Page(["1 234 567,50 €"], ["Item", "Price"])])[0].Widths[0] > "1 234 567,50 €".Length);

    [Fact]
    public void A_workbook_says_which_of_its_sheets_is_shown() =>
        Assert.Equal(["bookViews", "sheets"], Part(Write(SpreadsheetFormat.Excel, French, Page(["One"])), "xl/workbook.xml").Elements().Select(e => e.Name.LocalName));
}
