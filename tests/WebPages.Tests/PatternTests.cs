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

    [Theory]
    [InlineData(300, 100, 5, 120, "border-inline-start")]
    [InlineData(300, 100, 380, 4, "border-top")]
    public void A_thick_line_along_a_side_of_an_area_is_drawn_there(double x, double y, double wide, double high, string side)
    {
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 60).Fill(300, 100, 380, 120, new(215, 228, 222))
            .Fill(x, y, wide, high, DrawnPage.Green).Write("To bring", 324, 140).Write("Water and a warm coat", 324, 170));

        Assert.Empty(page.All("img"));
        // On the area itself, which keeps what it leaves around its texts.
        var area = Assert.Single(page.Root.Descendants(), e => page.Style(e, side) is { } line && line.Contains("solid", StringComparison.Ordinal));
        Assert.NotNull(page.Style(area, "background"));
        Assert.All(page.Style(area, "padding")!.Split(' ').Take(2), p => Assert.True(double.Parse(p.Replace("px", "", StringComparison.Ordinal), System.Globalization.CultureInfo.InvariantCulture) > 12, p));
        Assert.Contains("To bring", page.One("body").Value, StringComparison.Ordinal);
    }

    /// <summary>On paper, the ink of one line is not the same from side to side.</summary>
    [Fact]
    public void A_thick_line_under_the_header_is_its_border()
    {
        var page = new WrittenPage(new DrawnPage().Fill(0, 0, 794, 90, new(215, 228, 222)).Fill(0, 86, 794, 4, DrawnPage.Green)
            .Write("The town news", 60, 50, 24, true).Write("The garden is open every day of the week for all of the visitors", 60, 160));

        Assert.StartsWith("4px solid", page.Style(page.One("header"), "border-bottom"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_short_colored_line_over_a_pale_one_is_kept()
    {
        var page = new WrittenPage(new DrawnPage().Write("The garden is open every day of the week for all of the visitors", 60, 60).Fill(60, 100, 674, 1.3, new(214, 214, 214))
            .Fill(60, 99.5, 130, 2.5, DrawnPage.Green).Write("The garden is open every day of the week for all of the visitors", 60, 160));

        Assert.Equal(2, page.All("hr").Count);
    }

    [Fact]
    public void Two_lines_along_a_low_area_are_two_borders()
    {
        var page = new WrittenPage(new DrawnPage().Write("The garden is open every day of the week for all of the visitors", 60, 60).Fill(100, 100, 400, 40, new(215, 228, 222))
            .Fill(100, 100, 400, 4, DrawnPage.Green).Fill(100, 136, 400, 4, DrawnPage.Green).Write("Bring your boots", 130, 125)
            .Write("The garden is open every day of the week for all of the visitors", 60, 200));

        var area = page.With("Bring your boots");
        while (area.Name.LocalName != "body" && page.Style(area, "border-top") is null) area = area.Parent!;
        Assert.StartsWith("4px solid", page.Style(area, "border-top"), StringComparison.Ordinal);
        Assert.StartsWith("4px solid", page.Style(area, "border-bottom"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_line_that_gets_paler_is_drawn_once()
    {
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 60)
            .Fill(300, 100, 60, 1.3, new(214, 214, 214)).Fill(360, 100, 374, 1.3, new(180, 180, 180)));

        Assert.Single(page.All("hr"));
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
