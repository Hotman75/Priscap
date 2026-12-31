using PrinterApp.WebPages.Tests.Tools;
using SkiaSharp;

namespace PrinterApp.WebPages.Tests;

/// <summary>Nothing that was written may be lost without a word.</summary>
public sealed class LeftoverTests
{
    private const string Sentence = "The library opens again after six months of works";

    private static DrawnPage Menu() => new DrawnPage().Write(Sentence, 60, 100).Write("Leek soup", 60, 160).Write("7.50", 400, 160, read: "");

    [Fact]
    public void A_word_that_was_not_read_is_read_again()
    {
        var page = new WrittenPage(new ThreeReadings("7.50", "7.50", "7.50"), Menu());

        Assert.Contains("7.50", page.One("body").Value, StringComparison.Ordinal);
        Assert.Empty(page.All("img"));
    }

    [Theory]
    [InlineData("", "", "")]
    [InlineData("7.50", "1.50", "7.80")]
    [InlineData("7.80", "7.80", "7.50")]
    [InlineData("7.80", "7.80", "7.80")]
    [InlineData("o", "o", "o")]
    public void A_word_that_cannot_be_read_keeps_its_picture(string first, string second, string third)
    {
        var page = new WrittenPage(new ThreeReadings(first, second, third), Menu());

        Assert.Equal("Text that could not be read", WrittenPage.Attribute(page.One("img"), "alt"));
        Assert.DoesNotContain("7.", page.One("body").Value, StringComparison.Ordinal);
    }

    /// <summary>The ink says which one it is.</summary>
    [Theory]
    [InlineData("7.50", "7.50", "7.80")]
    [InlineData("7.50", "7.50", "")]
    [InlineData("7.50", "750", "750")]
    public void An_amount_read_in_different_ways_is_the_one_that_looks_like_its_ink(string first, string second, string third)
    {
        var page = new WrittenPage(new ThreeReadings(first, second, third), Menu());

        Assert.Contains("7.50", page.One("body").Value, StringComparison.Ordinal);
        Assert.Empty(page.All("img"));
    }

    /// <summary>Some figures are read as one number over all the copies.</summary>
    [Theory]
    [InlineData("777")]
    [InlineData("77", "7")]
    public void A_figure_read_once_for_all_the_copies_is_that_figure(params string[] read)
    {
        var page = new WrittenPage(new ThreeReadings(read), new DrawnPage().Write(Sentence, 60, 100).Write("Rooms", 60, 160).Write("7", 400, 160, read: ""));

        Assert.Contains("7", page.One("body").Value, StringComparison.Ordinal);
        Assert.DoesNotContain("77", page.One("body").Value, StringComparison.Ordinal);
        Assert.Empty(page.All("img"));
    }

    /// <summary>The same pixels read three times would only give the same mistake three times.</summary>
    [Fact]
    public void Each_copy_that_is_read_has_another_size()
    {
        var reader = new ThreeReadings("7.50", "7.50", "7.50");
        _ = new WrittenPage(reader, Menu());

        var widths = reader.InkWidths();
        Assert.Equal(3, widths.Count);
        Assert.All(new[] { (0, 1), (0, 2), (1, 2) }, p => Assert.True(Math.Abs(widths[p.Item1] - widths[p.Item2]) > 2));
    }

    [Theory]
    [InlineData("The library opens again in", "summer")]
    [InlineData("The library opens again in room", "7")]
    public void The_end_of_a_line_that_was_not_read_is_kept_too(string read, string missed)
    {
        var page = new WrittenPage(new DrawnPage().Write($"{read} {missed}", 60, 100, read: read).Write(Sentence, 60, 160));

        Assert.Contains(read, page.One("body").Value, StringComparison.Ordinal);
        Assert.Equal("Text that could not be read", WrittenPage.Attribute(page.One("img"), "alt"));
    }

    /// <summary>In a language that the computer does not read, nothing at all is.</summary>
    [Fact]
    public void A_page_without_any_word_read_keeps_all_of_its_lines()
    {
        var drawn = new DrawnPage(794, 1123);
        for (var i = 0; i < 48; i++) drawn.Write("Unknown letters", 60, 60 + i * 21, read: "");
        var reader = new ThreeReadings();
        var page = new WrittenPage(reader, drawn);

        Assert.Equal(48, page.All("img").Count);
        // Each place is read in two ways at most.
        Assert.InRange(reader.Calls, 1, 80);
    }

    /// <summary>One page with all that moves words around: columns, tables, boxes, lists, controls, colors, leaders.</summary>
    [Fact]
    public void Each_word_that_was_read_is_in_the_page()
    {
        var page = Everything();
        var written = new WrittenPage(page);

        // Without the spaces: a sign may join the word it touches.
        var left = string.Concat(written.One("body").Value.Where(c => !char.IsWhiteSpace(c)));
        foreach (var word in page.Words.Select(w => w.Text).OrderByDescending(w => w.Length))
        {
            var at = left.IndexOf(word, StringComparison.Ordinal);
            Assert.True(at >= 0, $"{word} is lost");
            left = left.Remove(at, word.Length);
        }
        Assert.Equal("", left);
    }

    private static DrawnPage Everything()
    {
        var page = new DrawnPage(794, 1123)
            .Fill(0, 0, 794, 70, DrawnPage.Green).Write("Alpha", 48, 45, 22, true, SKColors.White).Write("Bravo", 600, 44, color: SKColors.White).Write("Charlie", 680, 44, color: SKColors.White)
            .WriteAround(397, "Delta echo", 120, 30, true)
            .WriteJustified("Foxtrot golf hotel", 60, 330, 170).WriteJustified("india juliet kilo lima mike", 60, 330, 189).Write("november oscar.", 60, 208)
            .Fill(355, 155, 1.3, 60, DrawnPage.Line).Write("Papa quebec romeo", 380, 170).Write("sierra tango", 380, 189)
            .Lines([60, 280, 500, 734], [240, 274, 308]).Write("Uniform", 72, 262).Write("Victor", 292, 262).Write("1", 512, 262).Write("Whiskey", 72, 296).Write("-", 292, 296).Write("22", 512, 296)
            .Write("Xray", 60, 350).Dots(110, 690, 349).WriteTo(734, "333", 350)
            .Fill(60, 380, 300, 80, new(225, 235, 230), 8).Write("Yankee", 80, 410, 16, true).Write("zulu 4444", 80, 436)
            .Fill(400, 400, 140, 40, DrawnPage.Green, 6).WriteAround(470, "Anchor", 425, 14, true, SKColors.White)
            .Write("Basket", 60, 500).Frame(60, 510, 300, 36, 4).Write("Candle", 400, 500).Frame(400, 510, 300, 36, 4)
            .Write("Dragon falcon", 88, 590).Frame(60, 576, 16, 16)
            .Photo(400, 570, 200, 120)
            .WriteTo(734, "Harbor", 760).Write("5,", 60, 760).Write("(6)", 60, 790).Write("Island :", 60, 820);
        foreach (var (name, sum, y) in new[] { ("Jacket", "777.00", 870), ("Kettle", "8.00", 896), ("Ladder", "99.50", 922) }) page.Write(name, 460, y).WriteTo(734, sum, y);
        return page.Fill(0, 1050, 794, 73, new(30, 40, 60)).Write("Magnet needle", 48, 1090, color: SKColors.White);
    }

    /// <summary>The name stays a text, and the signature is whole.</summary>
    [Fact]
    public void A_signature_over_a_name_is_a_picture_and_the_name_a_text()
    {
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 100).Write("Mary Sample", 440, 200).Sign(420, 195, 160, 60));

        Assert.Contains("Mary Sample", page.One("body").Value, StringComparison.Ordinal);
        AssertCovers(page.One("img"), 160, 60);
    }

    [Theory]
    [InlineData(420, 100)]
    [InlineData(200, 220)]
    public void A_drawing_is_kept_however_large_it_is(double wide, double high)
    {
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 100).Sign(200, 300, wide, high));

        AssertCovers(page.One("img"), wide, high);
    }

    /// <summary>Without the part that goes out of the picture, it would be cut.</summary>
    [Fact]
    public void Ink_that_starts_in_a_picture_is_shown_up_to_its_end()
    {
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 60).Photo(60, 100, 200, 120).Sign(240, 160, 160, 60));

        AssertCovers(page.One("img"), 340, 120);
    }

    /// <summary>Too thick for a letter, and too small for an area of color.</summary>
    [Fact]
    public void A_small_plain_mark_is_kept()
    {
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 100).Fill(300, 180, 18, 18, DrawnPage.Green));

        AssertCovers(page.One("img"), 18, 18);
    }

    /// <summary>A zero, a circle and that letter look the same.</summary>
    [Fact]
    public void A_letter_that_may_be_a_figure_keeps_its_picture()
    {
        var page = new WrittenPage(new ThreeReadings("o", "o", "o"), new DrawnPage().Write(Sentence, 60, 100).Write("o", 400, 160, 20, read: ""));

        Assert.Single(page.All("img"));
    }

    /// <summary>One of its loops may look like a frame to fill in, or like an area of color.</summary>
    [Fact]
    public void A_small_shape_of_which_nothing_is_known_is_a_picture()
    {
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 100).Frame(300, 180, 36, 20).Fill(500, 175, 26, 24, DrawnPage.Green, 12));

        Assert.Equal(2, page.All("img").Count);
        Assert.Empty(page.All("input"));
    }

    [Fact]
    public void A_drawing_that_is_read_as_a_text_stays_a_drawing()
    {
        var page = new WrittenPage(new ThreeReadings("Wow", "Wow", "Wow"), new DrawnPage().Write(Sentence, 60, 100).Sign(300, 180, 90, 40));

        Assert.DoesNotContain("Wow", page.One("body").Value, StringComparison.Ordinal);
        AssertCovers(page.One("img"), 90, 40);
    }

    private static void AssertCovers(System.Xml.Linq.XElement image, double wide, double high)
    {
        Assert.InRange(double.Parse(WrittenPage.Attribute(image, "width")!, System.Globalization.CultureInfo.InvariantCulture), wide - 4, wide * 1.3 + 8);
        Assert.InRange(double.Parse(WrittenPage.Attribute(image, "height")!, System.Globalization.CultureInfo.InvariantCulture), high - 4, high * 1.3 + 8);
    }
}
