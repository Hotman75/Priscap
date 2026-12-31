using PrinterApp.WebPages.Tests.Tools;

namespace PrinterApp.WebPages.Tests;

/// <summary>A line whose first words alone are bold, such as a "Note:".</summary>
public sealed class BoldLeadTests
{
    private const string Rest = "the garden closes at five in the winter";

    [Theory]
    [InlineData("Please note:", 0)]
    [InlineData("Please note:", 0.5)]
    [InlineData("Warning :", 0.5)]
    public void The_first_words_alone_are_bold(string lead, double blur)
    {
        var page = new WrittenPage(Line(lead, true, false, blur));

        var strong = page.One("strong");
        Assert.Equal(lead, strong.Value);
        Assert.Equal($"{lead} {Rest}", strong.Parent!.Value.Trim());
        Assert.NotEqual("700", page.Style(strong.Parent, "font-weight"));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 0.5)]
    [InlineData(true, 0)]
    [InlineData(true, 0.5)]
    public void A_line_in_one_weight_stays_whole(bool isBold, double blur)
    {
        var page = new WrittenPage(Line("Please note:", isBold, isBold, blur));

        Assert.Empty(page.All("strong"));
        Assert.Contains($"Please note: {Rest}", page.One("body").Value, StringComparison.Ordinal);
    }

    /// <summary>A blur makes short words and capitals look heavier than they are.</summary>
    [Theory]
    [InlineData("WARNING:")]
    [InlineData("Time:")]
    [InlineData("iii:")]
    public void A_blurred_word_is_not_bold(string lead)
    {
        var drawn = new DrawnPage { Blur = 0.9 };
        string[] rests = [Rest, "of it", "minimum", "to be seen with him at 5 pm"];
        for (var i = 0; i < rests.Length; i++) drawn.Write(lead, 60, 100 + i * 40).Write(rests[i], 60 + DrawnPage.Measure(lead + " "), 100 + i * 40);
        for (var i = 0; i < 5; i++) drawn.Write($"The library opens again after six months of works {i}", 60, 400 + i * 40);

        Assert.Empty(new WrittenPage(drawn).All("strong"));
    }

    [Fact]
    public void The_label_of_a_field_keeps_its_bold_words()
    {
        var page = new WrittenPage(Line("First name:", true, false, 0).Frame(60, 112, 400, 32));

        Assert.Equal("First name:", page.One("strong").Value);
        Assert.Equal("label", page.One("strong").Parent!.Name.LocalName);
    }

    /// <summary>A cell has one weight: the one of most of its words.</summary>
    [Fact]
    public void A_cell_stays_bold()
    {
        var drawn = new DrawnPage().Lines([60, 460, 700], [80, 110, 140, 170]);
        for (var i = 0; i < 3; i++)
            drawn.Write("Opening hours of the library:", 68, 100 + i * 30, isBold: true)
                .Write("summer", 68 + DrawnPage.Measure("Opening hours of the library: ", isBold: true), 100 + i * 30)
                .Write("The garden is open", 468, 100 + i * 30);
        for (var i = 0; i < 5; i++) drawn.Write($"The library opens again after six months of works {i}", 60, 280 + i * 40);
        var page = new WrittenPage(drawn);

        var cells = page.All("td").Concat(page.All("th")).Where(c => c.Value.Contains("Opening hours", StringComparison.Ordinal)).ToArray();
        Assert.Equal(3, cells.Length);
        Assert.All(cells, c => Assert.Equal("700", page.Style(c, "font-weight")));
    }

    private static DrawnPage Line(string lead, bool isLeadBold, bool isRestBold, double blur)
    {
        var drawn = new DrawnPage { Blur = blur }.Write(lead, 60, 100, isBold: isLeadBold)
            .Write(Rest, 60 + DrawnPage.Measure(lead + " ", isBold: isLeadBold), 100, isBold: isRestBold);
        // Most of the page tells what is not bold.
        for (var i = 0; i < 5; i++) drawn.Write($"The library opens again after six months of works {i}", 60, 180 + i * 40);
        return drawn;
    }
}
