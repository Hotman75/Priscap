using PrinterApp.WebPages.Shapes;
using PrinterApp.WebPages.Sheets;
using PrinterApp.WebPages.Tests.Tools;

namespace PrinterApp.WebPages.Tests;

/// <summary>What fills an area with small marks is a picture, and neither a table nor many of them.</summary>
public sealed class PatternTests
{
    private const string Sentence = "The library opens again after six months of works";

    [Fact]
    public void A_fine_screen_is_a_picture_and_not_a_table()
    {
        double[] columns = [.. Enumerable.Range(0, 41).Select(i => 60.0 + i * 8)], rows = [.. Enumerable.Range(0, 31).Select(i => 140.0 + i * 8)];
        var reader = new ThreeReadings();
        var page = new WrittenPage(reader, new DrawnPage().Write(Sentence, 60, 100).Lines(columns, rows));

        Assert.Empty(page.All("table"));
        Assert.Single(page.All("img"));
        Assert.InRange(reader.Calls, 0, 1);
    }

    [Fact]
    public void Fine_level_lines_are_a_picture()
    {
        var drawn = new DrawnPage().Write(Sentence, 60, 60);
        for (var i = 0; i < 50; i++) drawn.Fill(60, 100 + i * 8, 500, 1.3, DrawnPage.Line);
        var page = new WrittenPage(drawn);

        Assert.Empty(page.All("hr"));
        Assert.Single(page.All("img"));
    }

    /// <summary>Its thousands of dots are in line whichever way they are followed.</summary>
    [Fact]
    public void No_frame_is_looked_for_in_the_dots_of_a_picture()
    {
        var drawn = new DrawnPage(400, 300);
        for (var y = 60; y < 240; y += 5) drawn.Dots(60, 340, y);
        using var document = new DrawnDocument(drawn);
        var cancellation = TestContext.Current.CancellationToken;
        var views = SheetViews.Of(SheetReader.Read(document, 0, [], cancellation), cancellation);

        Assert.NotEmpty(DashedFrameFinder.Find(views, [], cancellation));
        Assert.Empty(DashedFrameFinder.Find(views, [new(50, 50, 300, 200)], cancellation));
    }

    /// <summary>A sheet of squares has a table of many cells, with something in it.</summary>
    [Fact]
    public void Small_cells_with_words_are_a_table()
    {
        double[] columns = [.. Enumerable.Range(0, 31).Select(i => 60.0 + i * 11.5)], rows = [.. Enumerable.Range(0, 21).Select(i => 140.0 + i * 11.5)];
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 100).Lines(columns, rows).Write("8", 64, 150, 9));

        Assert.Single(page.All("table"));
    }

    [Fact]
    public void Marks_all_over_a_page_are_joined_and_none_is_lost()
    {
        var drawn = new DrawnPage().Write(Sentence, 60, 60);
        for (var i = 0; i < 300; i++) drawn.Fill(60 + i % 25 * 26, 100 + i / 25 * 34, 5, 11, DrawnPage.Ink);
        var page = new WrittenPage(drawn);

        var images = page.All("img");
        Assert.InRange(images.Count, 1, 100);
        var area = images.Sum(i => Size(i, "width") * Size(i, "height"));
        Assert.True(area > 0.9 * (24 * 26 + 5) * (11 * 34 + 11), $"only {area}");
    }

    private static double Size(System.Xml.Linq.XElement image, string name) =>
        double.Parse(WrittenPage.Attribute(image, name)!, System.Globalization.CultureInfo.InvariantCulture);
}
