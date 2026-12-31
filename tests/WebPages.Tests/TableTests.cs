using PrinterApp.WebPages.Tests.Tools;
using SkiaSharp;

namespace PrinterApp.WebPages.Tests;

public sealed class TableTests
{
    private static readonly double[] Columns = [60, 280, 500, 734], Rows = [100, 134, 168, 202];

    private static DrawnPage Ruled() => new DrawnPage()
        .Fill(60, 100, 674, 34, DrawnPage.Green)
        .Lines(Columns, Rows)
        .Write("Plan", 72, 122, 14, true, SKColors.White).Write("Visits", 292, 122, 14, true, SKColors.White).Write("Price", 512, 122, 14, true, SKColors.White)
        .Write("Discovery", 72, 156).Write("Three", 292, 156).WriteTo(722, "9.00", 156)
        .Write("Season", 72, 190).Write("Ten", 292, 190);

    [Fact]
    public void Lines_make_a_table_and_a_color_makes_its_heading()
    {
        var page = new WrittenPage(Ruled().WriteTo(722, "24.00", 190));

        var table = page.One("table");
        Assert.Equal(["Plan", "Visits", "Price"], table.Element("thead")!.Descendants("th").Select(c => c.Value));
        Assert.StartsWith("#", page.Style(table.Element("thead")!.Element("tr")!, "background"), StringComparison.Ordinal);
        Assert.Equal(["Discovery", "Three", "9.00", "Season", "Ten", "24.00"], table.Element("tbody")!.Descendants("td").Select(c => c.Value));
        Assert.StartsWith("1px solid #", page.Style(table.Descendants("td").First(), "border"), StringComparison.Ordinal);
        Assert.Equal("end", page.Style(page.With("24.00"), "text-align"));
        Assert.Equal(["width:33%", "width:33%", "width:35%"], table.Descendants("col").Select(c => WrittenPage.Attribute(c, "style")));
    }

    [Fact]
    public void Aligned_texts_are_a_table_without_lines()
    {
        var drawn = new DrawnPage();
        foreach (var (name, count, price, y) in new[] { ("Seeds", "12", "48.00", 100), ("Glass", "2", "165.50", 124), ("Paint", "1", "29.90", 148) })
            drawn.Write(name, 60, y).Write(count, 380, y).WriteTo(734, price, y);
        var page = new WrittenPage(drawn);

        Assert.Equal(["Seeds", "12", "48.00", "Glass", "2", "165.50", "Paint", "1", "29.90"], page.All("td").Select(c => c.Value));
        Assert.Equal("end", page.Style(page.With("165.50"), "text-align"));
        Assert.Null(page.Style(page.With("12"), "border"));
    }

    [Fact]
    public void The_dot_and_the_minus_of_a_table_without_lines_are_written()
    {
        var drawn = new DrawnPage();
        foreach (var (name, count, price, y) in new[] { ("Seeds", "• Free", "48.00", 100), ("Refund", "• Half", "- 45.00", 124), ("Paint", "• Free", "29.90", 148) })
            drawn.Write(name, 60, y).Write(count, 380, y).WriteTo(734, price, y);
        var page = new WrittenPage(drawn);

        Assert.Equal(["Seeds", "• Free", "48.00", "Refund", "• Half", "- 45.00", "Paint", "• Free", "29.90"], page.All("td").Select(c => c.Value));
    }

    /// <summary>Every other row is colored, and nothing else shows where the cells are.</summary>
    [Fact]
    public void Colored_rows_belong_to_their_table()
    {
        var drawn = new DrawnPage().Fill(60, 100, 674, 30, DrawnPage.Green).Fill(60, 160, 674, 30, new(225, 232, 240)).Fill(60, 220, 674, 30, new(225, 232, 240));
        string[] names = ["Item", "Seeds", "Glass", "Paint", "Nails"], prices = ["Price", "48.00", "165.50", "29.90", "7.20"];
        for (var i = 0; i < 5; i++)
        {
            SKColor? color = i == 0 ? SKColors.White : null;
            drawn.Write(names[i], 72, 120 + i * 30, isBold: i == 0, color: color).Write(prices[i], 722 - DrawnPage.Measure(prices[i], 14, i == 0), 120 + i * 30, isBold: i == 0, color: color);
        }
        var page = new WrittenPage(drawn);

        var rows = page.One("table").Descendants("tr").ToArray();
        Assert.Equal(names.Zip(prices, (n, p) => n + p), rows.Select(r => r.Value));
        Assert.Equal([true, false, true, false, true], rows.Select(r => page.Style(r, "background") is not null));
        Assert.Equal(["Item", "Price"], page.All("th").Select(c => c.Value));
    }

    [Fact]
    public void Lines_under_the_rows_stay_in_a_table_as_narrow_as_it_was()
    {
        var drawn = new DrawnPage().Write("A text on the left, long before the sums of the page", 60, 90);
        foreach (var (name, sum, y) in new[] { ("Sum", "240.00", 140), ("Tax", "48.00", 172), ("Total", "288.00", 204) })
            drawn.Write(name, 460, y).WriteTo(734, sum, y).Fill(450, y + 10, 284, 1.3, DrawnPage.Line);
        var page = new WrittenPage(drawn);

        var table = page.One("table");
        Assert.Equal(["Sum240.00", "Tax48.00", "Total288.00"], table.Descendants("tr").Select(r => r.Value));
        Assert.All(table.Descendants("tr"), r => Assert.StartsWith("1px solid #", page.Style(r, "border-bottom") ?? page.Style(r.Elements().First(), "border-bottom"), StringComparison.Ordinal));
        Assert.Empty(page.All("hr"));
        Assert.InRange(page.Size(table, "max-width"), 270, 300);
    }

    [Fact]
    public void A_table_with_many_columns_slides_on_a_phone()
    {
        double[] columns = [60, 180, 300, 420, 540, 660];
        var drawn = new DrawnPage().Lines(columns, [100, 134, 168]);
        for (var i = 0; i < 5; i++) drawn.Write($"First{i}", columns[i] + 10, 122).Write($"Second{i}", columns[i] + 10, 156);
        var page = new WrittenPage(drawn);

        Assert.Equal(10, page.All("td").Count);
        Assert.Equal("auto", page.Style(page.One("table").Parent!, "overflow-x"));
    }

    [Fact]
    public void A_cell_without_a_word_is_read_again()
    {
        var reader = new ThreeReadings("24.00", "24.00", "24.00");
        var page = new WrittenPage(reader, Ruled().Write("24.00", 680, 190, read: ""));

        Assert.Equal(1, reader.Calls);
        Assert.Equal("24.00", page.All("td")[^1].Value);
        Assert.Empty(page.All("img"));
    }

    [Theory]
    [InlineData("24.00", "21.00", "74.00")]
    [InlineData("24.00", "", "24.00")]
    [InlineData("24.00", "", "")]
    [InlineData("", "", "")]
    public void A_cell_read_in_different_ways_keeps_its_picture(string first, string second, string third)
    {
        var page = new WrittenPage(new ThreeReadings(first, second, third), Ruled().Write("24.00", 680, 190, read: ""));

        var cell = page.All("td")[^1];
        Assert.StartsWith("data:image/jpeg;base64,", WrittenPage.Attribute(cell.Element("img")!, "src"), StringComparison.Ordinal);
        Assert.Equal("Text that could not be read", WrittenPage.Attribute(cell.Element("img")!, "alt"));
        Assert.DoesNotContain("24.00", page.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_cell_stays_empty()
    {
        var reader = new ThreeReadings("1", "1", "1");
        var page = new WrittenPage(reader, Ruled());

        Assert.Equal(0, reader.Calls);
        Assert.Equal("", page.All("td")[^1].Value);
    }

    [Fact]
    public void A_dash_alone_in_a_cell_is_kept()
    {
        var page = new WrittenPage(Ruled().Write("-", 600, 190));

        Assert.Equal("-", page.All("td")[^1].Value);
    }

    [Theory]
    [InlineData("-", "45.00 €")]
    [InlineData("−", "45.00")]
    [InlineData("–", "€45.00")]
    public void A_minus_stays_with_its_amount(string minus, string amount)
    {
        var page = new WrittenPage(Ruled().Write($"{minus} {amount}", 600, 190));

        Assert.Equal($"{minus}{amount}", page.All("td")[^1].Value.Replace($"{minus} ", minus, StringComparison.Ordinal));
    }

    [Fact]
    public void The_dot_of_an_item_is_written_in_a_cell()
    {
        var page = new WrittenPage(Ruled().Write("•", 512, 190).Write("Free", 528, 190));

        Assert.Equal("• Free", page.All("td")[^1].Value);
    }

    /// <summary>The end of such a heading is not a text that was missed in the second cell.</summary>
    [Fact]
    public void A_heading_over_two_columns_is_written_once()
    {
        var reader = new ThreeReadings("ing", "ing", "ing");
        var drawn = new DrawnPage().Write("Characteristics", 215, 122, 16).Write("Seeds", 72, 156).Write("Four", 292, 156).Write("48.00", 512, 156);
        foreach (var y in new[] { 100, 134, 168 }) drawn.Fill(60, y, 675, 1.3, DrawnPage.Line);
        drawn.Fill(60, 100, 1.3, 68, DrawnPage.Line).Fill(734, 100, 1.3, 68, DrawnPage.Line).Fill(280, 134, 1.3, 34, DrawnPage.Line).Fill(500, 134, 1.3, 34, DrawnPage.Line);
        var page = new WrittenPage(reader, drawn);

        Assert.Equal(0, reader.Calls);
        Assert.Equal("CharacteristicsSeedsFour48.00", string.Concat(page.All("tr").Select(r => r.Value)));
        Assert.Empty(page.All("img"));
    }

    [Fact]
    public void A_very_large_table_is_not_read_again_without_end()
    {
        double[] columns = [.. Enumerable.Range(0, 23).Select(i => 20.0 + i * 34)], rows = [.. Enumerable.Range(0, 21).Select(i => 20.0 + i * 30)];
        var drawn = new DrawnPage(794, 660).Lines(columns, rows);
        for (var i = 0; i < 440; i++) drawn.Write("8", columns[i % 22] + 12, rows[i / 22] + 20, read: "");
        var reader = new ThreeReadings();
        var page = new WrittenPage(reader, drawn);

        Assert.Equal(400, reader.Calls);
        Assert.Equal(440, page.All("img").Count);
    }
}
