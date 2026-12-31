using PrinterApp.WebPages.Letters;
using PrinterApp.WebPages.Tests.Tools;

namespace PrinterApp.WebPages.Tests;

/// <summary>Amounts are short: they are read in several ways, and compared with their ink.</summary>
public sealed class AmountReadingTests
{
    private static readonly double[] Columns = [60, 280, 500, 734], Rows = [100, 134, 168];

    private static DrawnPage Table(string amount) => new DrawnPage().Lines(Columns, Rows)
        .Write("Item", 72, 122).Write("Count", 292, 122).Write("Price", 512, 122).Write("Seeds", 72, 156).Write("One", 292, 156)
        .Write(amount, 617 - DrawnPage.Measure(amount) / 2, 156, read: "");

    private static string LastCell(WrittenPage page) => page.All("td").Concat(page.All("th")).Last().Value;

    [Theory]
    [InlineData("5 €", "5€")]
    [InlineData("12 €", "12€")]
    [InlineData("9 h 00", "9h00")]
    [InlineData("20 %", "20%")]
    public void The_space_of_an_amount_is_the_one_of_its_ink(string amount, string read)
    {
        var page = new WrittenPage(new ThreeReadings(read, read, read), Table(amount));

        Assert.Equal(amount.Replace(' ', '\u00A0'), LastCell(page));
        Assert.Empty(page.All("img"));
    }

    [Theory]
    [InlineData("12€")]
    [InlineData("4.50")]
    public void An_amount_without_a_space_does_not_get_one(string amount) =>
        Assert.Equal(amount, LastCell(new WrittenPage(new ThreeReadings(amount, amount, amount), Table(amount))));

    /// <summary>The point is so small that reading may miss it: the ink has it.</summary>
    [Fact]
    public void A_point_that_was_seen_and_not_read_is_written() =>
        Assert.Equal("4.50", LastCell(new WrittenPage(new ThreeReadings("450", "450", "450"), Table("4.50"))).Replace(',', '.'));

    [Theory]
    [InlineData("84", "34")]
    [InlineData("36", "38")]
    [InlineData("120", "20")]
    public void A_wrong_figure_is_not_written_even_when_it_is_always_the_same(string amount, string read)
    {
        var page = new WrittenPage(new ThreeReadings(read, read, read), Table(amount));

        Assert.Single(page.All("img"));
        Assert.DoesNotContain(read, page.One("body").Value, StringComparison.Ordinal);
    }

    /// <summary>A lost sign makes another amount: a picture is better than a wrong one.</summary>
    [Theory]
    [InlineData("$-5", "$5")]
    [InlineData("€-12", "€12")]
    [InlineData("10-150", "10150")]
    [InlineData("2-100", "2100")]
    [InlineData("5:30", "530")]
    [InlineData("12:30", "1230")]
    [InlineData("1:250", "1250")]
    [InlineData("12.50-", "12.50")]
    [InlineData("1,250", "1.250")]
    [InlineData("1.250", "1,250")]
    [InlineData("4,50", "4.50")]
    [InlineData("1 250", "1.250")]
    [InlineData("12 500", "12,500")]
    [InlineData("1 250 €", "1.250€")]
    [InlineData("25 £", "25€")]
    [InlineData("5 €", "5£")]
    [InlineData("1/2", "12")]
    [InlineData("5-10", "5.10")]
    [InlineData("-5", "+5")]
    public void A_sign_that_is_lost_or_taken_for_another_leaves_a_picture(string amount, string read)
    {
        var page = new WrittenPage(new ThreeReadings(read, read, read), Table(amount));

        Assert.Equal("", LastCell(page));
        Assert.Single(page.All("img"));
    }

    [Theory]
    [InlineData("12:30")]
    [InlineData("9:05")]
    [InlineData("8:00")]
    [InlineData("14:30")]
    [InlineData("4,50")]
    [InlineData("1,250")]
    public void An_amount_that_is_read_well_is_written(string amount) =>
        Assert.Equal(amount, LastCell(new WrittenPage(new ThreeReadings(amount, amount, amount), Table(amount))));

    [Theory]
    [InlineData("Size")]
    [InlineData("Oslo")]
    [InlineData("So")]
    [InlineData("ID")]
    [InlineData("Dose")]
    public void A_short_word_with_letters_like_figures_is_written(string word)
    {
        var page = new WrittenPage(new ThreeReadings(word, word, word), Table(word));

        Assert.Equal(word, LastCell(page));
        Assert.Empty(page.All("img"));
    }

    [Theory]
    [InlineData("12:30:45", true)]
    [InlineData("00:11:22:33:44:55", false)]
    public void An_amount_has_few_colons(string text, bool isAmount) => Assert.Equal(isAmount, AmountGuess.IsAmount(text));

    [Fact]
    public void The_picture_of_an_amount_stays_where_it_was_in_its_cell()
    {
        var page = new WrittenPage(new ThreeReadings("", "", ""), Table("5 €"));

        var cell = page.All("td").Concat(page.All("th")).Last();
        Assert.Single(cell.Descendants("img"));
        Assert.Equal("center", page.Style(cell, "text-align"));
    }
}
