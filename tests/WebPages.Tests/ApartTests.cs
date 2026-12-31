using PrinterApp.WebPages.Tests.Tools;

namespace PrinterApp.WebPages.Tests;

/// <summary>What stands far from the start of the page still does.</summary>
public sealed class ApartTests
{
    private const string Sentence = "The library opens again after six months of works, and everybody is welcome there";

    [Fact]
    public void A_signature_stays_under_the_words_over_it()
    {
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 100).Write("The head of the library", 420, 300).Sign(424, 350, 200, 60));

        var words = page.Style(page.With("The head of the library"), "margin-inline-start");
        Assert.NotNull(words);
        Assert.StartsWith("min(36", words, StringComparison.Ordinal);
        // On a phone, they move back together.
        Assert.Contains("max(0px,100% - ", words, StringComparison.Ordinal);
        Assert.Equal(words, page.Style(page.One("img"), "margin-inline-start"));
    }

    [Fact]
    public void What_starts_with_the_page_has_no_margin()
    {
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 100).Write("The head of the library", 60, 300).Photo(60, 350, 300, 200));

        Assert.Null(page.Style(page.With("The head of the library"), "margin-inline-start"));
        Assert.Null(page.Style(page.One("img"), "margin-inline-start"));
    }

    [Fact]
    public void A_centered_text_stays_centered()
    {
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 100).WriteAround(397, "The end", 300));

        Assert.Null(page.Style(page.With("The end"), "margin-inline-start"));
        Assert.Equal("center", page.Style(page.With("The end"), "text-align"));
    }

    [Fact]
    public void A_centered_picture_stays_centered()
    {
        var page = new WrittenPage(new DrawnPage().Photo(272, 40, 250, 180).WriteAround(397, "The town library", 250).Write(Sentence, 60, 320));

        Assert.Equal("auto", page.Style(page.One("img"), "margin-inline-start"));
        Assert.Equal("auto", page.Style(page.One("img"), "margin-inline-end"));
    }

    /// <summary>The second line of a step starts under its words, not under its number.</summary>
    [Fact]
    public void The_number_of_a_step_stands_before_its_lines()
    {
        var indent = DrawnPage.Measure("1. ");
        var page = new WrittenPage(new DrawnPage()
            .Write("1. Heat the oven while the butter is melting in the small", 60, 100).Write("pan on the stove.", 60 + indent, 120)
            .Write("2. Pour the milk over the flour and mix them for a long", 60, 160).Write("time with a spoon.", 60 + indent, 180));

        var steps = page.All("p").Where(p => p.Value.Contains(". ", StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, steps.Length);
        Assert.All(steps, s =>
        {
            Assert.InRange(page.Size(s, "padding-inline-start"), indent - 3, indent + 3);
            Assert.Equal(-page.Size(s, "padding-inline-start"), page.Size(s, "text-indent"));
        });
    }
}
