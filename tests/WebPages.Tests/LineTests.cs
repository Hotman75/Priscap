using PrinterApp.WebPages.Tests.Tools;
using SkiaSharp;

namespace PrinterApp.WebPages.Tests;

/// <summary>Which words make a line, which lines make a paragraph, and what stands between them.</summary>
public sealed class LineTests
{
    [Fact]
    public void Words_set_apart_to_fill_a_column_stay_in_their_line()
    {
        string[] lines = ["The old mill opens its doors again", "after works. Children will", "shape a small loaf of bread and take", "it home once it is baked."];
        var drawn = new DrawnPage();
        for (var i = 0; i < 3; i++) drawn.WriteJustified(lines[i], 60, 330, 100 + i * 19);
        drawn.Write(lines[3], 60, 157);
        for (var i = 0; i < 4; i++) drawn.Write("Another column on the right side", 380, 100 + i * 19);
        var page = new WrittenPage(drawn);

        Assert.Equal(string.Join(' ', lines), page.All("p")[0].Value);
        Assert.Empty(page.All("table"));
    }

    /// <summary>Its edges are those of the text over it, but only one of its spaces is wide.</summary>
    [Fact]
    public void An_amount_at_the_end_of_a_line_is_not_a_word_of_it()
    {
        const string text = "This is what the club paid for the year";
        var right = 60 + DrawnPage.Measure(text);
        var page = new WrittenPage(new DrawnPage().Write(text, 60, 100).Write("Rooms and tools", 60, 119).Write("for all the", 60 + DrawnPage.Measure("Rooms and tools "), 119).WriteTo(right, "24", 119));

        Assert.Equal("24", page.With("24").Value);
    }

    /// <summary>A quotation mark is often read apart: the word it touches goes on up to it.</summary>
    [Fact]
    public void A_sign_read_apart_does_not_push_the_next_word_out_of_its_line()
    {
        var drawn = new DrawnPage().Write("We have made it all again, says", 60, 100).Write("the frame and the gears", 60, 119).Write("»,", 60 + DrawnPage.Measure("the frame and the gears "), 119)
            .Write("says", 60 + DrawnPage.Measure("the frame and the gears ») , "), 119).Write("the head of the group.", 60, 138);
        var page = new WrittenPage(drawn);

        Assert.Equal("We have made it all again, says the frame and the gears », says the head of the group.", page.One("p").Value);
    }

    [Fact]
    public void An_indented_line_starts_a_paragraph()
    {
        const string line = "The site is open on every day of the week, from ten to six, and";
        var page = new WrittenPage(new DrawnPage()
            .Write(line, 60, 100).Write(line, 60, 119).Write("the gate is on the left.", 60, 138)
            .Write(line, 82, 157).Write(line, 60, 176).Write("the shop too.", 60, 195));

        Assert.Equal([$"{line} {line} the gate is on the left.", $"{line} {line} the shop too."], page.All("p").Select(p => p.Value));
    }

    /// <summary>Joined, a street and a town would no longer be an address.</summary>
    [Fact]
    public void Short_lines_that_end_early_stay_lines()
    {
        var page = new WrittenPage(new DrawnPage()
            .Write("12 Linden Lane", 60, 100).Write("Sampleville", 60, 119)
            .Write("The library opens again after six months of works, and everybody is welcome to visit the rooms on", 60, 200).Write("the first floor.", 60, 219));

        Assert.Equal(["12 Linden Lane", "Sampleville"], page.All("p")[0].Nodes().OfType<System.Xml.Linq.XText>().Select(t => t.Value.Trim()));
        Assert.Single(page.All("br"));
    }

    [Fact]
    public void Lines_that_end_at_the_margin_still_do()
    {
        var page = new WrittenPage(new DrawnPage()
            .Write("Linden Workshop", 60, 100, 22, true).Write("12 Linden Lane", 60, 122).Write("Sampleville", 60, 141).Write("Open on Mondays", 60, 160).WriteTo(734, "Invoice", 110, 22, true).WriteTo(734, "Number 2026-118", 131).WriteTo(734, "The 3rd of April", 151)
            .Write("The library opens again after six months of works, and everybody is welcome to visit the rooms on", 60, 240).Write("the first floor, or to help with the garden that is behind it when the weather is fine enough.", 60, 259));

        Assert.Equal("end", page.Style(page.With("Number 2026-118").Parent!, "text-align"));
        Assert.Same(page.With("Number 2026-118").Parent, page.With("The 3rd of April").Parent);
    }

    /// <summary>As wide as each other, they look like a paragraph.</summary>
    [Fact]
    public void A_number_and_a_date_at_the_margin_are_not_one_text()
    {
        var page = new WrittenPage(new DrawnPage()
            .Write("Linden Workshop", 60, 100, 22, true).WriteTo(734, "Number 26-118", 100).WriteTo(734, "3 October 2026", 119)
            .Write("The library opens again after six months of works, and everybody is welcome to visit the rooms on", 60, 240).Write("the first floor.", 60, 259));

        Assert.InRange(DrawnPage.Measure("Number 26-118") - DrawnPage.Measure("3 October 2026"), -4, 4);
        Assert.Single(page.All("br"));
    }

    [Fact]
    public void Dots_lead_from_a_dish_to_its_price()
    {
        var page = new WrittenPage(new DrawnPage()
            .Write("Leek soup", 60, 100).Dots(140, 690, 99).WriteTo(734, "7.50", 100)
            .Write("Apple tart", 60, 130).Dots(140, 690, 129).WriteTo(734, "6.00", 130));

        Assert.Equal(["Leek soup", "7.50", "Apple tart", "6.00"], page.One("body").Descendants().Where(e => !e.HasElements && e.Value.Length > 0).Select(e => e.Value));
        Assert.Equal(2, page.Root.Descendants().Count(e => Styles(page, e).Contains("dotted", StringComparison.Ordinal)));
        Assert.Empty(page.All("img"));
    }

    [Fact]
    public void Lines_between_columns_are_kept_and_leave_a_phone()
    {
        var drawn = new DrawnPage().Fill(290, 90, 1.3, 120, DrawnPage.Line).Fill(530, 90, 1.3, 120, DrawnPage.Line);
        for (var i = 0; i < 6; i++) drawn.Write("A text in a first column", 60, 105 + i * 19).Write("A text in the next one", 310, 105 + i * 19).Write("A text in the last one", 550, 105 + i * 19);
        var page = new WrittenPage(drawn);

        var ruled = page.Root.Descendants().Where(e => page.Style(e, "border-inline-start") is not null).ToArray();
        Assert.Equal(2, ruled.Length);
        Assert.All(ruled, r => Assert.StartsWith("between", WrittenPage.Attribute(r, "class"), StringComparison.Ordinal));
        Assert.Contains("[class^=between]{border:0!important", page.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void A_bar_beside_a_quote_stays_beside_it()
    {
        var page = new WrittenPage(new DrawnPage()
            .Write("The library opens again after six months of works, and everybody is welcome.", 60, 100)
            .Fill(60, 140, 4, 50, DrawnPage.Green).Write("Walking is a way to read", 82, 160, 18, isItalic: true).Write("the land.", 82, 184, 18, isItalic: true)
            .Write("The path starts behind the mill and follows the river for a mile or two.", 60, 240));

        var bar = Assert.Single(page.Root.Descendants(), e => page.Style(e, "border-inline-start") is not null);
        Assert.Equal("Walking is a way to read the land.", bar.Value.Trim());
        // It is a part of the quote, on a phone too.
        Assert.StartsWith("ruled", WrittenPage.Attribute(bar, "class"), StringComparison.Ordinal);
    }

    private static string Styles(WrittenPage page, System.Xml.Linq.XElement element) =>
        string.Concat(new[] { "border-bottom", "border-top" }.Select(n => page.Style(element, n)));

    [Fact]
    public void A_minus_at_the_start_of_a_line_is_not_the_dash_of_a_list()
    {
        var page = new WrittenPage(new DrawnPage().Write("The library opens again after six months", 60, 100).Write("- 45.00", 60, 160));

        Assert.Empty(page.All("ul"));
        Assert.Equal("- 45.00", page.All("p")[1].Value);
    }

    /// <summary>White letters that leave their color would not be seen any more.</summary>
    [Fact]
    public void Dishes_on_a_color_stay_on_it()
    {
        var white = SKColors.White;
        var page = new WrittenPage(new DrawnPage().Write("The library opens again", 60, 60).Fill(40, 100, 714, 200, new(30, 40, 60)).Write("Menu", 60, 140, 24, true, white)
            .Write("Leek soup", 60, 200, color: white).Dots(140, 680, 199, white).Write("7.50", 700, 200, color: white)
            .Write("Apple tart", 60, 240, color: white).Dots(140, 680, 239, white).Write("6.00", 700, 240, color: white));

        foreach (var text in new[] { "Leek soup", "7.50", "Apple tart", "6.00" })
            Assert.Contains(page.With(text).Ancestors(), e => page.Style(e, "background") is not null);
    }

    /// <summary>The sign before the number was not read with it.</summary>
    [Fact]
    public void A_degree_is_put_right_after_another_sign()
    {
        var left = 60 + DrawnPage.Measure("Order of the library ");
        var page = new WrittenPage(new DrawnPage().Write("Order of the library", 60, 100).Write("(", left, 100).Write("N° 12", left + DrawnPage.Measure("("), 100, read: "No 12"));

        Assert.Equal("Order of the library (N° 12", page.One("body").Value.Trim());
    }

    [Fact]
    public void The_lines_of_a_numbered_step_stay_together()
    {
        const string line = "Mix the flour and the eggs in a large bowl, then add the milk";
        var under = 60 + DrawnPage.Measure("1. ");
        var page = new WrittenPage(new DrawnPage().Write($"1. {line}", 60, 100).Write("little by little.", under, 119).Write($"2. {line}", 60, 146).Write("little by little.", under, 165));

        Assert.Equal(2, page.Root.Element("body")!.Descendants().Count(e => !e.HasElements && e.Value.EndsWith($"{line} little by little.", StringComparison.Ordinal)));
    }

    /// <summary>It stands as high as the middle of the letters: a full stop would be at their foot.</summary>
    [Fact]
    public void A_dot_read_as_a_full_stop_still_starts_an_item()
    {
        var drawn = new DrawnPage().Write("To buy", 60, 80, 20, true);
        foreach (var (text, foot, sign) in new[] { ("Flour", 120, "•"), ("Three eggs", 142, "."), ("Milk", 164, "•") }) drawn.Write("•", 64, foot, read: sign).Write(text, 84, foot);
        var page = new WrittenPage(drawn);

        Assert.Equal(["Flour", "Three eggs", "Milk"], page.One("ul").Elements("li").Select(l => l.Value));
    }
}
