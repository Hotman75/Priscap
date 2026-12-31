using System.Globalization;
using PrinterApp.WebPages.Tests.Tools;
using SkiaSharp;

namespace PrinterApp.WebPages.Tests;

/// <summary>The text of a poster stays in its picture, and can be selected there.</summary>
public sealed class PictureTextTests
{
    [Fact]
    public void The_text_over_a_photo_can_be_selected_where_it_is()
    {
        var page = new WrittenPage(new DrawnPage().Photo(60, 100, 600, 400).Write("Night of the stars", 120, 300, 40, true, SKColors.White));

        var text = page.One("text");
        Assert.Equal("Night of the stars", text.Value);
        Assert.InRange(Number("x"), 55, 66);
        Assert.InRange(Number("y"), 190, 210);
        Assert.InRange(Number("textLength"), DrawnPage.Measure(text.Value, 40, true) - 12, DrawnPage.Measure(text.Value, 40, true) + 12);
        // Heard once, with the picture.
        Assert.Equal("true", WrittenPage.Attribute(page.One("svg"), "aria-hidden"));
        Assert.Contains(text.Value, WrittenPage.Attribute(page.One("img"), "alt"), StringComparison.Ordinal);

        double Number(string name) => double.Parse(WrittenPage.Attribute(text, name)!, CultureInfo.InvariantCulture);
    }

    [Fact]
    public void A_photo_without_text_is_only_a_picture() =>
        Assert.Empty(new WrittenPage(new DrawnPage().Write("A text above the picture", 60, 80).Photo(60, 120, 300, 200)).All("svg"));
}
