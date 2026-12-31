using System.Globalization;
using PrinterApp.Export.Spreadsheets;

namespace PrinterApp.Export.Tests;

public sealed class NumberReaderTests
{
    private static string? Read(string text, char? mark = null) => new NumberReader(mark).Read(text)?.Value.ToString("0.############", CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("12", "12")]
    [InlineData("0", "0")]
    [InlineData("12,5", "12.5")]
    [InlineData("0,250", "0.25")]
    [InlineData("1 234,56 €", "1234.56")]
    [InlineData("1\u00A0234\u202F567", "1234567")]
    [InlineData("$1,234.56", "1234.56")]
    [InlineData("1.234,56 EUR", "1234.56")]
    [InlineData("1'234.50 CHF", "1234.5")]
    [InlineData("1,234,567", "1234567")]
    [InlineData("- 5,00 €", "-5")]
    [InlineData("−5", "-5")]
    [InlineData("€-12", "-12")]
    [InlineData("-$5", "-5")]
    [InlineData("5,5 %", "0.055")]
    [InlineData("1.234.567 €", "1234567")]
    [InlineData("1.234.567,50", "1234567.5")]
    public void An_amount_is_a_number(string text, string value) => Assert.Equal(value, Read(text));

    [Theory]
    [InlineData("")]
    [InlineData("€")]
    [InlineData("0612345678")]
    [InlineData("06 12 34 56 78")]
    [InlineData("12/10/2026")]
    [InlineData("12.10.2026")]
    [InlineData("9 h 00")]
    [InlineData("812 m")]
    [InlineData("12 34")]
    [InlineData("1,23,456")]
    [InlineData("1234567890123456")]
    [InlineData("$5 €")]
    [InlineData("--5")]
    [InlineData("2-100")]
    [InlineData("1 234,567 890")]
    [InlineData("192.168.100.200")]
    [InlineData("555.123.456")]
    public void What_only_looks_like_one_stays_a_text(string text) => Assert.Null(Read(text));

    [Fact]
    public void A_mark_that_can_be_read_in_two_ways_follows_the_rest_of_the_document()
    {
        Assert.Null(Read("1,250"));
        Assert.Equal("1.25", Read("1,250", ','));
        Assert.Equal("1250", Read("1,250", '.'));
        Assert.Null(Read("2.1", ','));
    }

    [Fact]
    public void The_mark_of_a_document_is_that_of_most_of_its_amounts()
    {
        Assert.Equal("1.25", NumberReader.For(["12,50", "3,20 €", "2.1", "1,250"]).Read("1,250")?.Value.ToString("0.##", CultureInfo.InvariantCulture));
        Assert.Null(NumberReader.For(["12,50", "2.10"]).Read("1,250"));
        Assert.Null(NumberReader.For(["12,50 €", "$2.10"]).Read("1,250"));
        Assert.Equal(1250, NumberReader.For(["84.00"]).Read("1,250")?.Value);
    }

    [Theory]
    [InlineData("$1,250", "555.123.4567", "555.987.6543")]
    [InlineData("$1,250", "192.168.1.1")]
    [InlineData("$1,250", "12.10.2026", "555.123.456")]
    [InlineData("1.250 €", "2.1", "2.2", "9.30")]
    public void What_is_not_an_amount_does_not_tell_the_mark(string amount, params string[] others) =>
        Assert.Null(NumberReader.For([amount, .. others]).Read(amount));

    [Fact]
    public void Phones_do_not_hide_the_mark_of_the_amounts() =>
        Assert.Equal(1250, NumberReader.For(["$12.50", "555.123.4567", "555.987.6543", "$1,250"]).Read("$1,250")?.Value);
}
