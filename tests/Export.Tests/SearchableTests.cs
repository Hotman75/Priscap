using PrinterApp.Documents;
using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Editing.Tests.Tools;
using PrinterApp.Export.Tests.Tools;

namespace PrinterApp.Export.Tests;

public sealed class SearchableTests : ExportTest
{
    [Fact]
    public void A_scan_kept_as_it_is_can_be_searched()
    {
        using var work = Scan(2);
        using var document = work.Open();

        var pdf = Pdf(document, new() { Words = [Words("Invoice"), Words("Receipt")] }, out var result);

        Assert.Equal(0, result.PagesDrawn);
        Assert.Equal(("Invoice", "Receipt"), (PdfText.Read(pdf).Trim(), PdfText.Read(pdf, 1).Trim()));
    }

    [Fact]
    public void A_file_made_lighter_can_still_be_searched_and_holds_its_size()
    {
        using var work = Photos(2);
        using var document = work.Open();
        var maximum = Pdf(document).Length / 3;

        var pdf = Pdf(document, new(MaximumBytes: maximum) { Words = [Words("Invoice"), Words("Receipt")] }, out var result);

        Assert.True(result is { Fits: true, PagesDrawn: 2 });
        Assert.True(pdf.Length <= maximum);
        Assert.Equal("Receipt", PdfText.Read(pdf, 1).Trim());
    }

    [Fact]
    public void The_page_of_a_pdf_keeps_its_own_text_only()
    {
        var own = WithText();
        using var document = Reopen(own);

        var pdf = Pdf(document, new() { Words = [Words("Again")] }, out _);

        Assert.Equal(PdfText.Read(own), PdfText.Read(pdf));
    }

    [Fact]
    public void A_scanner_that_only_makes_pdf_files_gives_a_searchable_one_too()
    {
        using var work = Scan(1);
        using var scan = work.Open();
        using var document = Reopen(Pdf(scan));

        var pdf = Pdf(document, new() { Words = [Words("Invoice")] }, out var result);

        Assert.Equal(0, result.PagesDrawn);
        Assert.Equal("Invoice", PdfText.Read(pdf).Trim());
    }

    [Fact]
    public void Each_page_needs_its_words()
    {
        using var work = Scan(2);
        using var document = work.Open();

        Assert.Throws<ArgumentException>(() => Pdf(document, new() { Words = [Words("Alone")] }, out _));
    }

    private byte[] WithText()
    {
        using var work = Scan(1);
        using var document = work.Open();
        return Pdf(document, new() { Words = [Words("Own")] }, out _);
    }

    private static PageWord[] Words(string text) => [new(text, new(0.1, 0.2), new(0.4, 0.2), new(0.1, 0.17))];
}
