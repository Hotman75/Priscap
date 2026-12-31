using PrinterApp.WebPages.Tests.Tools;

namespace PrinterApp.WebPages.Tests;

/// <summary>Without its minus, an amount says the opposite.</summary>
public sealed class AmountTests
{
    /// <param name="amount">Its sign is not read.</param>
    private static DrawnPage Refund(string amount) =>
        new DrawnPage().Write("The library opens again after six months of works", 60, 100).Write("Refund", 60, 160)
            .Write(amount[..^5], 400, 160, read: "").Write("45.00", 400 + DrawnPage.Measure(amount[..^5]), 160);

    [Theory]
    [InlineData("- 45.00")]
    [InlineData("-45.00")]
    [InlineData("\u2212 45.00")]
    [InlineData("\u2013 45.00")]
    public void An_amount_whose_minus_was_not_read_keeps_its_picture(string amount)
    {
        var page = new WrittenPage(new ThreeReadings("45.00", "45.00", "45.00"), Refund(amount));

        var image = page.One("img");
        Assert.Equal("Text that could not be read", WrittenPage.Attribute(image, "alt"));
        // All of it, and not only its minus.
        Assert.True(double.Parse(WrittenPage.Attribute(image, "width")!, System.Globalization.CultureInfo.InvariantCulture) >= DrawnPage.Measure(amount) - 2);
        Assert.DoesNotContain("45.00", page.One("body").Value, StringComparison.Ordinal);
    }

    [Fact]
    public void An_amount_read_again_with_its_minus_is_written()
    {
        var page = new WrittenPage(new ThreeReadings("-45.00", "-45.00", "-45.00"), Refund("-45.00"));

        Assert.Contains("-45.00", page.One("body").Value, StringComparison.Ordinal);
        Assert.Empty(page.All("img"));
    }

    [Fact]
    public void An_amount_read_again_as_another_one_keeps_its_picture()
    {
        var page = new WrittenPage(new ThreeReadings("-46.00", "-46.00", "-46.00"), Refund("-45.00"));

        Assert.Single(page.All("img"));
        Assert.DoesNotContain("46.00", page.One("body").Value, StringComparison.Ordinal);
    }

    [Fact]
    public void In_a_table_the_picture_of_an_amount_stays_in_its_cell()
    {
        var drawn = new DrawnPage().Lines([60, 280, 500, 734], [100, 134, 168])
            .Write("Item", 72, 122).Write("Count", 292, 122).Write("Price", 512, 122).Write("Refund", 72, 156).Write("1", 292, 156).Write("-", 512, 156, read: "").Write("45.00", 521, 156);
        var page = new WrittenPage(new ThreeReadings("45.00", "45.00", "45.00"), drawn);

        Assert.Single(page.All("td").Concat(page.All("th")).Last().Descendants("img"));
        Assert.Equal("ItemCountPriceRefund1", string.Concat(page.All("tr").Select(r => r.Value.Trim())));
    }

    /// <summary>The picture is the only one that says what the sign is.</summary>
    [Fact]
    public void An_amount_read_again_with_another_sign_keeps_its_picture()
    {
        var page = new WrittenPage(new ThreeReadings("=45.00", "=45.00", "=45.00"), Refund("=45.00"));

        Assert.Single(page.All("img"));
        Assert.DoesNotContain("45.00", page.One("body").Value, StringComparison.Ordinal);
    }

    /// <summary>In a poor scan, the bar of a figure comes off.</summary>
    [Fact]
    public void A_broken_figure_is_not_a_minus()
    {
        var reader = new ThreeReadings();
        var drawn = new DrawnPage().Write("4.50", 60, 200, 40);
        var page = new WrittenPage(reader, drawn.Fill(60, 187.4, 13.5, 2.4, drawn.Paper).Fill(72, 188, 2.4, 8, drawn.Paper));

        Assert.Equal(0, reader.Calls);
        Assert.Contains("4.50", page.One("body").Value, StringComparison.Ordinal);
    }

    /// <summary>The bar of a figure, or a line under a text, is not a minus.</summary>
    [Fact]
    public void An_amount_without_a_minus_is_not_read_again()
    {
        var reader = new ThreeReadings("-7.45", "-7.45", "-7.45");
        var page = new WrittenPage(reader, new DrawnPage().Write("Seeds 7.45", 60, 100).Write("Glass 5.70", 60, 140).Write("Paint - 2.30", 60, 180));

        Assert.Equal(0, reader.Calls);
        Assert.Empty(page.All("img"));
    }
}
