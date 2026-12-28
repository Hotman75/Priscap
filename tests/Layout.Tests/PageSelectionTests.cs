namespace PrinterApp.Layout.Tests;

public class PageSelectionTests
{
    [Theory]
    [InlineData("", "1 2 3 4 5 6 7 8 9 10")]
    [InlineData("  ", "1 2 3 4 5 6 7 8 9 10")]
    [InlineData("4", "4")]
    [InlineData("1-3, 5, 8-", "1 2 3 5 8 9 10")]
    [InlineData("-3", "1 2 3")]
    [InlineData("1 – 3", "1 2 3")]
    [InlineData("1 3;5", "1 3 5")]
    [InlineData("8 - , 2", "8 9 10 2")]
    [InlineData("8-, 2", "8 9 10 2")]
    [InlineData("5, - 3", "5 1 2 3")]
    [InlineData("3-1", "3 2 1")]
    [InlineData("2,2", "2 2")]
    [InlineData("10-", "10")]
    [InlineData("1\u00a0-\u00a02", "1 2")]
    public void Pages_come_in_the_order_asked(string text, string expected)
    {
        Assert.Equal(PageSelectionError.None, PageSelection.Parse(text, 10, out var pages));
        Assert.Equal(expected, string.Join(' ', pages.Select(p => p + 1)));
    }

    [Theory]
    [InlineData("0", PageSelectionError.NoSuchPage)]
    [InlineData("11", PageSelectionError.NoSuchPage)]
    [InlineData("11-", PageSelectionError.NoSuchPage)]
    [InlineData("8-12", PageSelectionError.NoSuchPage)]
    [InlineData("99999999999999", PageSelectionError.NoSuchPage)]
    [InlineData("a", PageSelectionError.NotUnderstood)]
    [InlineData("1-2-3", PageSelectionError.NotUnderstood)]
    [InlineData("-", PageSelectionError.NotUnderstood)]
    [InlineData("1 - - 3", PageSelectionError.NotUnderstood)]
    [InlineData("1--3", PageSelectionError.NotUnderstood)]
    [InlineData(",", PageSelectionError.NotUnderstood)]
    [InlineData("1.5", PageSelectionError.NotUnderstood)]
    [InlineData("+3", PageSelectionError.NotUnderstood)]
    public void A_mistake_is_named(string text, PageSelectionError expected)
    {
        Assert.Equal(expected, PageSelection.Parse(text, 10, out var pages));
        Assert.Empty(pages);
    }

    [Fact]
    public void A_text_cannot_ask_for_endless_pages() =>
        Assert.Equal(PageSelectionError.TooManyPages, PageSelection.Parse(string.Join(',', Enumerable.Repeat("1-5000", 1000)), 5000, out _));
}
