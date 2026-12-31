using PrinterApp.Export.Spreadsheets;
using PrinterApp.WebPages.Tests.Tools;
using SkiaSharp;

namespace PrinterApp.WebPages.Tests;

/// <summary>The cells of a spreadsheet stand as the texts do on the paper.</summary>
public sealed class SpreadsheetTests
{
    private static SpreadsheetPage Read(DrawnPage page, params string[] again)
    {
        using var document = new DrawnDocument(page);
        return Assert.Single(SpreadsheetReader.Read(document, [page.Words], new ThreeReadings(again), "en", TestContext.Current.CancellationToken));
    }

    private static string[] Texts(SpreadsheetPage page) => [.. page.Rows.Select(r => string.Join('|', r.Select(c => c?.Text)))];

    /// <summary>On a web page, they could be the circles of a drawing.</summary>
    [Fact]
    public void A_zero_alone_on_its_page_stays_a_figure() => Assert.Equal(["0"], Texts(Read(new DrawnPage().Write("0", 60, 60))));

    private static DrawnPage Bill() => new DrawnPage()
        .Write("Bill of the workshop", 60, 60)
        .Lines([60, 280, 500, 734], [100, 134, 168])
        .Write("Item", 72, 122).Write("Count", 292, 122).WriteTo(722, "Price", 122)
        .Write("Seeds", 72, 156).Write("2", 292, 156).WriteTo(722, "12.50", 156);

    [Fact]
    public void A_table_keeps_its_rows_after_the_text_above_it()
    {
        var page = Read(Bill());

        Assert.Equal(["Bill of the workshop", "", "Item|Count|Price", "Seeds|2|12.50"], Texts(page));
        Assert.All(page.Rows[3], c => Assert.True(c!.IsInTable));
        Assert.False(page.Rows[0][0]!.IsInTable);
        Assert.Equal(CellSide.End, page.Rows[3][2]!.Side);
    }

    [Fact]
    public void The_totals_stand_under_the_last_columns()
    {
        var page = Read(Bill().Lines([500, 617, 734], [200, 234, 268])
            .Write("Tax", 512, 222).WriteTo(722, "2.50", 222).Write("Total", 512, 256).WriteTo(722, "15.00", 256));

        Assert.Equal(["", "|Tax|2.50", "|Total|15.00"], Texts(page)[^3..]);
    }

    [Fact]
    public void Texts_side_by_side_are_in_columns_side_by_side()
    {
        var page = Read(new DrawnPage()
            .Write("The green workshop", 60, 60).Write("12 mill road", 60, 80)
            .Write("Letter to the guests", 480, 60).Write("Third of October", 480, 80));

        Assert.Equal(["The green workshop|Letter to the guests", "12 mill road|Third of October"], Texts(page));
    }

    [Fact]
    public void A_cell_that_cannot_be_read_is_doubtful()
    {
        var page = Read(new DrawnPage().Lines([60, 280, 500], [100, 134, 168])
            .Write("Item", 72, 122).Write("Price", 292, 122).Write("Seeds", 72, 156).Write("84", 292, 156, read: ""), "34", "34", "34");

        Assert.Equal((true, ""), (page.Rows[^1][1]!.IsDoubtful, page.Rows[^1][1]!.Text));
        Assert.False(page.Rows[^1][0]!.IsDoubtful);
    }

    [Fact]
    public void It_is_doubtful_too_in_a_table_whose_last_line_is_half_erased()
    {
        var lines = new SKColor(90, 90, 90);
        var page = Read(new DrawnPage().Fill(60, 100, 440, 1.2, lines).Fill(60, 134, 440, 1.2, lines).Fill(60, 168, 440, 1.2, lines).Fill(60, 100, 1.2, 69, lines).Fill(280, 100, 1.2, 69, lines).Fill(500, 100, 1.2, 42, lines)
            .Write("Item", 72, 122).Write("Price", 292, 122).Write("Seeds", 72, 156).Write("84", 292, 156, read: ""), "34", "34", "34");

        Assert.Equal(["Item|Price", "Seeds|"], Texts(page));
        Assert.True(page.Rows[^1][1]!.IsDoubtful);
    }

    [Fact]
    public void A_box_to_tick_does_not_say_that_it_is_empty()
    {
        var page = Read(new DrawnPage().Frame(60, 100, 16, 16).Write("By letter", 84, 113));

        Assert.Equal(["By letter"], Texts(page));
    }

    [Fact]
    public void An_empty_page_has_no_cell() => Assert.Empty(Read(new DrawnPage()).Rows);
}
