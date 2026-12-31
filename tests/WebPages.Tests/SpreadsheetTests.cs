using PrinterApp.Export.Spreadsheets;
using PrinterApp.WebPages.Grids;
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

    private static DrawnPage NoLineBetweenRows() => new DrawnPage().Lines([60, 280, 500], [100, 134, 210])
        .Write("Item", 72, 122).WriteTo(488, "Price", 122)
        .Write("Seeds", 72, 154).WriteTo(488, "100", 154)
        .Write("Pots", 72, 176).WriteTo(488, "250", 176)
        .Write("Soil", 72, 198).WriteTo(488, "300", 198);

    [Fact]
    public void Amounts_one_above_the_other_in_a_cell_have_a_row_each() =>
        Assert.Equal(["Item|Price", "Seeds|100", "Pots|250", "Soil|300"], Texts(Read(NoLineBetweenRows())));

    [Fact]
    public void An_amount_stays_in_front_of_its_name_when_another_name_has_none()
    {
        var page = Read(new DrawnPage().Lines([60, 280, 500], [100, 134, 210])
            .Write("Item", 72, 122).WriteTo(488, "Price", 122)
            .Write("Seeds", 72, 154).WriteTo(488, "100", 154)
            .Write("On demand", 72, 176)
            .Write("Soil", 72, 198).WriteTo(488, "300", 198));

        Assert.Equal(["Item|Price", "Seeds|100", "On demand|", "Soil|300"], Texts(page));
    }

    [Fact]
    public void Two_figures_in_a_cell_are_not_a_larger_number()
    {
        var page = Read(new DrawnPage().Lines([60, 280, 500], [100, 134, 190])
            .Write("Item", 72, 122).Write("Price", 292, 122)
            .Write("Seeds", 72, 156).Write("100", 292, 156).Write("250", 400, 156));

        var cell = page.Rows[^1][1]!;
        Assert.Equal("100 250", cell.Text);
        Assert.True(cell.IsOnlyText);
    }

    [Fact]
    public void An_amount_on_two_lines_stays_one_cell()
    {
        var page = Read(new DrawnPage().Lines([60, 280, 360], [100, 134, 190])
            .Write("Item", 72, 122).Write("Price", 292, 122)
            .Write("Seeds for", 72, 154).Write("12", 292, 154)
            .Write("the garden", 72, 176).Write("345,00", 292, 176));

        Assert.Equal(["Item|Price", "Seeds for the garden|12 345,00"], Texts(page));
        Assert.True(page.Rows[^1][1]!.IsOnlyText);
    }

    [Fact]
    public void A_name_between_two_amounts_keeps_them_both()
    {
        var page = Read(new DrawnPage().Lines([60, 280, 500], [100, 134, 200])
            .Write("Item", 72, 122).Write("Price", 292, 122)
            .Write("Seeds", 72, 170).Write("100", 292, 154).Write("250", 292, 186));

        Assert.Equal(["Item|Price", "Seeds|100 250"], Texts(page));
    }

    [Fact]
    public void An_amount_that_cannot_be_read_among_others_is_doubtful_at_its_place()
    {
        var page = Read(new DrawnPage().Lines([60, 280, 500], [100, 134, 210])
            .Write("Item", 72, 122).Write("Price", 292, 122)
            .Write("Seeds", 72, 154).Write("100", 292, 154)
            .Write("Pots", 72, 176).Write("84", 292, 176, read: "")
            .Write("Soil", 72, 198).Write("300", 292, 198), "34", "34", "34");

        Assert.Equal(["Item|Price", "Seeds|100", "Pots|", "Soil|300"], Texts(page));
        Assert.True(page.Rows[2][1]!.IsDoubtful);
    }

    [Fact]
    public void Several_amounts_that_cannot_be_read_are_all_doubtful()
    {
        var page = Read(new DrawnPage().Lines([60, 280, 360, 500], [100, 134, 210])
            .Write("Item", 72, 122).Write("Count", 292, 122).Write("Price", 372, 122)
            .Write("Seeds", 72, 154).Write("1", 292, 154).Write("100", 372, 154, read: "")
            .Write("Pots", 72, 176).Write("2", 292, 176).Write("84", 372, 176, read: "")
            .Write("Soil", 72, 198).Write("3", 292, 198).Write("300", 372, 198, read: ""));

        Assert.Equal(["Item|Count|Price", "Seeds|1|", "Pots|2|", "Soil|3|"], Texts(page));
        Assert.All(page.Rows.Skip(page.Rows.Count - 3), r => Assert.True(r[2]!.IsDoubtful));
        Assert.All(page.Rows.Skip(page.Rows.Count - 3), r => Assert.False(r[1]!.IsDoubtful));
    }

    [Theory]
    [InlineData("1 250", "345,00")]
    [InlineData("06 12 34", "56 78")]
    public void A_number_on_two_lines_is_never_two_numbers(string first, string second)
    {
        var page = Read(new DrawnPage().Lines([60, 280, 400], [100, 134, 190])
            .Write("Item", 72, 122).Write("Number", 292, 122)
            .Write("Seeds for", 72, 154).Write(first, 292, 154)
            .Write("the garden", 72, 176).Write(second, 292, 176));

        Assert.Equal(["Item|Number", $"Seeds for the garden|{first} {second}"], Texts(page));
        Assert.True(page.Rows[^1][1]!.IsOnlyText);
    }

    [Fact]
    public void Whole_phones_one_above_the_other_have_a_row_each()
    {
        var page = Read(new DrawnPage().Lines([60, 280, 440], [100, 134, 190])
            .Write("Name", 72, 122).Write("Phone", 292, 122)
            .Write("Martin", 72, 154).Write("06 12 34 56 78", 292, 154)
            .Write("Durand", 72, 176).Write("06 98 76 54 32", 292, 176));

        Assert.Equal(["Name|Phone", "Martin|06 12 34 56 78", "Durand|06 98 76 54 32"], Texts(page));
    }

    [Fact]
    public void A_value_between_two_lines_of_a_table_is_of_neither()
    {
        SheetRow[] names = [Row(100, 13, "Seeds"), Row(116, 13, "Pots")];
        SheetRow[] amounts = [Row(108, 10, "350")];

        Assert.Equal(["Seeds", "|350", "Pots"], SheetRow.SideBySide([names, amounts], SheetRow.SameLine).Select(r => string.Join('|', r.Cells.Select(c => c?.Text))));
    }

    [Fact]
    public void A_row_goes_with_the_nearest_one()
    {
        SheetRow[] names = [Row(95, 13, "Bill 12"), Row(114, 13, "To pay")];
        SheetRow[] amounts = [Row(106, 25, "1 250,00")];

        Assert.Equal(["Bill 12", "To pay|1 250,00"], SheetRow.SideBySide([names, amounts]).Select(r => string.Join('|', r.Cells.Select(c => c?.Text))));
    }

    private static SheetRow Row(double middle, double height, string text) => new(middle, height, [new(text)]);

    [Fact]
    public void Texts_side_by_side_stay_at_their_height()
    {
        var page = Read(new DrawnPage()
            .Write("Rent of the hall", 60, 60).Write("Chairs and tables", 60, 80).Write("Cleaning after", 60, 100)
            .Write("Paid in October", 480, 80).Write("Paid in November", 480, 100));

        Assert.Equal(["Rent of the hall", "Chairs and tables|Paid in October", "Cleaning after|Paid in November"], Texts(page));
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
