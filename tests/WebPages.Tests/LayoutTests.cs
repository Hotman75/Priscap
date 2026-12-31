using PrinterApp.WebPages.Tests.Tools;
using SkiaSharp;

namespace PrinterApp.WebPages.Tests;

/// <summary>What stands where on the paper becomes the parts of a real page.</summary>
public sealed class LayoutTests
{
    private const string Sentence = "The library opens again after six months";

    [Fact]
    public void A_band_at_the_top_is_a_header_with_links()
    {
        var page = new WrittenPage(new DrawnPage()
            .Fill(0, 0, 794, 80, DrawnPage.Green)
            .Write("Garden", 48, 50, 22, true, SKColors.White)
            .Write("Home", 560, 48, 14, false, SKColors.White).Write("Shop", 630, 48, 14, false, SKColors.White).Write("Contact", 695, 48, 14, false, SKColors.White)
            .Write(Sentence, 48, 160).Write("and the rooms were painted again.", 48, 180));

        var header = page.One("header");
        Assert.StartsWith("#", page.Style(header, "background"), StringComparison.Ordinal);
        Assert.Equal(["Home", "Shop", "Contact"], header.Descendants("nav").Single().Elements("a").Select(a => a.Value));
        Assert.Equal("#fff", page.Style(header.Descendants("a").First(), "color"));
        Assert.Contains("Garden", header.Value, StringComparison.Ordinal);
        Assert.Equal($"{Sentence} and the rooms were painted again.", page.One("main").Descendants("p").Single().Value);
    }

    /// <summary>The place under the name of an event, and not under its time.</summary>
    [Fact]
    public void A_text_under_the_second_one_of_a_line_stays_under_it()
    {
        var page = new WrittenPage(new DrawnPage().Write("Program of the day", 60, 80, 24, true)
            .Write("10:30", 60, 140, 14, true).Write("Opening of the garden", 160, 140, 14, true).Write("In front of the old mill", 160, 160, 12)
            .Write("11:15", 60, 200, 14, true).Write("Bread for the children", 160, 200, 14, true).Write("Under the large tree", 160, 220, 12));

        foreach (var place in new[] { "In front of the old mill", "Under the large tree" })
        {
            var margin = page.Style(page.With(place), "margin-inline-start");
            Assert.Matches(@"^min\((9[6-9]|10[0-4])px,30%\)$", margin);
        }
        Assert.Null(page.Style(page.With("10:30"), "margin-inline-start"));
    }

    [Fact]
    public void Two_columns_are_a_grid_that_a_phone_puts_in_one()
    {
        var drawn = new DrawnPage().Write("News", 48, 80, 28, true);
        for (var i = 0; i < 4; i++) drawn.Write(Sentence, 48, 130 + i * 19);
        for (var i = 0; i < 4; i++) drawn.Write("Another text stands on the right side", 430, 130 + i * 19);
        var page = new WrittenPage(drawn);

        var grid = Assert.Single(page.All("div"), d => page.Style(d, "display") == "grid");
        Assert.StartsWith("grid", WrittenPage.Attribute(grid, "class"), StringComparison.Ordinal);
        Assert.Equal(2, grid.Elements().Count());
        Assert.StartsWith(Sentence, grid.Elements().First().Value.Trim(), StringComparison.Ordinal);
        Assert.StartsWith("Another", grid.Elements().Last().Value.Trim(), StringComparison.Ordinal);
        Assert.Contains("@media (max-width:640px){[class^=grid]{grid-template-columns:1fr!important}", page.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void Titles_are_ranked_and_a_centered_one_stays_centered()
    {
        var page = new WrittenPage(new DrawnPage()
            .WriteAround(397, "Annual report", 90, 30, true)
            .Write("First part", 60, 150, 20, true)
            .Write(Sentence + " and the garden too, with many new plants near", 60, 185).Write("the gate.", 60, 204)
            .WriteTo(734, "The secretary", 260));

        Assert.Equal("Annual report", page.One("h1").Value);
        Assert.Equal("center", page.Style(page.One("h1"), "text-align"));
        Assert.Equal("First part", page.One("h2").Value);
        Assert.Null(page.Style(page.One("h2"), "text-align"));
        Assert.Equal("end", page.Style(page.With("The secretary"), "text-align"));
    }

    [Fact]
    public void Dots_make_a_list_even_when_they_are_read_apart()
    {
        var drawn = new DrawnPage().Write("To do", 60, 80, 20, true);
        (string Text, int Foot)[] items = [("Repair the door", 120), ("Paint the gate", 142), ("Cut the hedge", 164)];
        foreach (var item in items) drawn.Write("•", 64, item.Foot);
        foreach (var item in items) drawn.Write(item.Text, 84, item.Foot);
        var page = new WrittenPage(drawn);

        Assert.Equal(["Repair the door", "Paint the gate", "Cut the hedge"], page.One("ul").Elements("li").Select(l => l.Value));
        Assert.DoesNotContain("•", page.Html, StringComparison.Ordinal);
    }

    /// <summary>Their straight strokes look like frames, and their thick ones like areas of color.</summary>
    [Fact]
    public void Very_large_letters_are_a_text_and_not_shapes()
    {
        var page = new WrittenPage(new DrawnPage().Write("BED AND BOARD", 60, 160, 64, true).Write(Sentence, 60, 220));

        Assert.Equal("BED AND BOARD", page.One("h1").Value);
        Assert.Empty(page.All("input"));
        Assert.Empty(page.All("img"));
    }

    [Fact]
    public void A_leaning_page_is_written_as_a_straight_one()
    {
        var drawn = new DrawnPage(lean: 0.04).Write("Opening hours", 60, 80, 20, true).Lines([60, 280, 500, 734], [100, 134, 168, 202]);
        for (var i = 0; i < 9; i++) drawn.Write($"Cell{i}", 72 + i % 3 * 220, 122 + i / 3 * 34);
        for (var i = 0; i < 5; i++) drawn.Write(Sentence + " and the garden too, with many plants", 60, 260 + i * 19);
        var page = new WrittenPage(drawn);

        Assert.Equal("Opening hours", page.One("h1").Value);
        Assert.Equal(Enumerable.Range(0, 9).Select(i => $"Cell{i}"), page.One("table").Descendants("td").Select(c => c.Value));
        Assert.Single(page.All("p"));
        Assert.Empty(page.All("img"));
    }

    [Fact]
    public void A_page_read_from_the_right_says_so_and_keeps_its_order()
    {
        var drawn = new DrawnPage()
            .Fill(60, 40, 300, 100, new(225, 235, 230)).WriteFromRight("שלום עולם", 330, 95)
            .WriteFromRight("ברוכים הבאים לגן שלנו", 734, 95);
        var page = new WrittenPage(drawn);

        var body = page.One("body");
        Assert.Equal("rtl", WrittenPage.Attribute(body, "dir"));
        Assert.True(body.Value.IndexOf("ברוכים הבאים לגן שלנו", StringComparison.Ordinal) < body.Value.IndexOf("שלום עולם", StringComparison.Ordinal));
        Assert.DoesNotContain("text-align:right", page.Html, StringComparison.Ordinal);
    }

    /// <summary>Their lines are level: from left to right, an event would be given the place of another.</summary>
    [Fact]
    public void Two_programs_side_by_side_are_read_one_after_the_other()
    {
        var drawn = new DrawnPage();
        foreach (var (x, day) in new[] { (60.0, "Saturday"), (420.0, "Sunday") })
        {
            drawn.Write(day, x, 100, 20, true);
            for (var i = 0; i < 4; i++) drawn.Write($"{day[..2]}{i} am", x, 150 + i * 48).Write($"{day} event {i}", x + 90, 150 + i * 48, 14, true).Write($"{day} place {i}", x + 90, 168 + i * 48, 12);
        }
        var text = new WrittenPage(drawn).One("body").Value;

        Assert.True(text.LastIndexOf("Saturday", StringComparison.Ordinal) < text.IndexOf("Sunday", StringComparison.Ordinal), text);
        for (var i = 0; i < 4; i++) Assert.InRange(text.IndexOf($"Sunday place {i}", StringComparison.Ordinal) - text.IndexOf($"Sunday event {i}", StringComparison.Ordinal), 1, 40);
    }

    [Fact]
    public void Two_lists_under_their_own_lines_are_read_one_after_the_other()
    {
        var drawn = new DrawnPage();
        foreach (var (x, day) in new[] { (60.0, "Saturday"), (420.0, "Sunday") })
        {
            drawn.Write(day, x, 100, 20, true).Fill(x, 110, 314, 1.5, DrawnPage.Line);
            // At close and even steps, they would be a table.
            foreach (var y in new[] { 150, 190, 270, 300 }) drawn.Write($"{day} event {y}", x, y);
        }
        var text = new WrittenPage(drawn).One("body").Value;

        Assert.True(text.LastIndexOf("Saturday", StringComparison.Ordinal) < text.IndexOf("Sunday", StringComparison.Ordinal), text);
    }

    [Fact]
    public void Rows_of_names_and_values_are_still_read_by_rows()
    {
        var drawn = new DrawnPage();
        for (var i = 0; i < 5; i++) drawn.Write($"Name {i}", 60, 100 + i * 40).Write($"Value {i}", 420, 100 + i * 40);
        var text = new WrittenPage(drawn).One("body").Value;

        for (var i = 0; i < 4; i++) Assert.True(text.IndexOf($"Value {i}", StringComparison.Ordinal) < text.IndexOf($"Name {i + 1}", StringComparison.Ordinal), text);
    }

    /// <summary>The upright line belongs to the title: nothing is beside it.</summary>
    [Fact]
    public void A_title_after_an_upright_line_is_written()
    {
        var page = new WrittenPage(new DrawnPage()
            .Fill(60, 40, 4, 40, DrawnPage.Green).Write("The green workshop", 76, 70, 26, isBold: true)
            .Fill(60, 100, 680, 1.4, DrawnPage.Line)
            .Write("The doors open at nine on the first day.", 60, 140));

        page.With("The green workshop");
        page.With("The doors open at nine on the first day.");
    }

    [Fact]
    public void Lines_of_a_cell_that_end_on_purpose_do_so_on_the_web_page()
    {
        var page = new WrittenPage(new DrawnPage().Lines([60, 380, 734], [100, 134, 210])
            .Write("Place", 72, 122).Write("Day", 392, 122)
            .Write("12 mill road", 72, 156).Write("Greenfield", 72, 178).Write("Monday", 392, 156));

        Assert.Single(page.One("table").Descendants("br"));
        // A browser takes the end of such an element for a second one.
        Assert.DoesNotContain("</br>", page.Html, StringComparison.Ordinal);
    }
}
