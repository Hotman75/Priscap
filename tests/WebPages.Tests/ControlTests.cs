using PrinterApp.Imaging;
using PrinterApp.WebPages.Html;
using PrinterApp.WebPages.Letters;
using PrinterApp.WebPages.Plan;
using PrinterApp.WebPages.Tests.Tools;
using SkiaSharp;

namespace PrinterApp.WebPages.Tests;

/// <summary>What is made to be filled in, ticked or pressed on a screen.</summary>
public sealed class ControlTests
{
    [Fact]
    public void A_short_text_in_the_middle_of_a_color_is_a_button()
    {
        var page = new WrittenPage(new DrawnPage()
            .Write("Come and see us", 60, 90)
            .Fill(60, 120, 130, 44, DrawnPage.Green, 8).WriteAround(125, "Book now", 147, 14, true, SKColors.White));

        var button = page.One("button");
        Assert.Equal("Book now", button.Value);
        Assert.Equal("button", WrittenPage.Attribute(button, "type"));
        Assert.Equal("#fff", page.Style(button, "color"));
        Assert.Equal("700", page.Style(button, "font-weight"));
        Assert.InRange(page.Size(button, "border-radius"), 5, 11);
    }

    [Fact]
    public void An_empty_frame_is_a_field_named_by_the_text_above_it()
    {
        var page = new WrittenPage(new DrawnPage()
            .Write("First name", 60, 90).Frame(60, 100, 320, 38, 4)
            .Write("Your message", 60, 180).Frame(60, 190, 674, 110, 4)
            .Frame(60, 340, 320, 38, 4));

        Assert.Equal("dialog", WrittenPage.Attribute(page.One("form"), "method"));
        var inputs = page.All("input");
        Assert.Equal(2, inputs.Count);
        Assert.Equal(["First name", "Your message"], page.All("label").Select(l => l.Value));
        Assert.Equal(["first-name", "your-message"], page.All("label").Select(l => WrittenPage.Attribute(l, "for")));
        Assert.Equal("first-name", WrittenPage.Attribute(inputs[0], "id"));
        Assert.Equal("your-message", WrittenPage.Attribute(page.One("textarea"), "id"));
        Assert.Equal("Field", WrittenPage.Attribute(inputs[1], "aria-label"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Û")]
    [InlineData("□")]
    public void A_small_square_is_a_box_to_tick_whatever_is_read_there(string? read)
    {
        var drawn = new DrawnPage().Write("Your choice", 60, 80);
        if (read is not null) drawn.Write("H", 61, 118, 23, false, new SKColor(244, 244, 244), read);
        var page = new WrittenPage(drawn.Frame(60, 101, 18, 18).Write("Send me the news", 88, 115));

        Assert.Equal("checkbox", WrittenPage.Attribute(page.One("input"), "type"));
        Assert.Equal("Send me the news", page.One("label").Value);
        if (read is not null) Assert.DoesNotContain(read, page.Html, StringComparison.Ordinal);
    }

    /// <summary>With a name for each, all of them could be chosen, and none taken back.</summary>
    [Fact]
    public void Only_one_of_the_round_boxes_of_a_question_can_be_chosen()
    {
        var look = new Look(WebFont.Load(["No such font"])[0], 14, false);
        var blocks = new Block[] { Text("How will you come?", 80), Round("By train", 110), Round("By bus", 140), Round("On foot", 170), Text("Which day?", 230), Round("Monday", 260), Round("Friday", 290) };
        var plan = new PagePlan(new(PixelImage.Create(794, 400, PixelFormat.Rgb24), 794, 400, []), blocks, look, null, false);
        var page = PageWriter.Write(plan, true, new(), new(), WebPageWording.English, TestContext.Current.CancellationToken);

        var boxes = page.Descendants("input").ToArray();
        Assert.All(boxes, b => Assert.Equal("radio", WrittenPage.Attribute(b, "type")));
        Assert.Equal(["by-train", "by-train", "by-train", "monday", "monday"], boxes.Select(b => WrittenPage.Attribute(b, "name")));
        Assert.Equal(["by-train", "by-bus", "on-foot", "monday", "friday"], boxes.Select(b => WrittenPage.Attribute(b, "id")));

        Passage Text(string text, double y) => new(new(88, y, 120, 14), [text], look, new(20, 20, 20), 19, null, []);
        Tick Round(string label, double y) => new(new(60, y, 148, 16), new(new(60, y, 16, 16), new(90, 90, 90), 1, 8), true, Text(label, y));
    }

    [Fact]
    public void The_dot_of_a_button_is_written()
    {
        var page = new WrittenPage(new DrawnPage().Write("Come and see us", 60, 90)
            .Fill(60, 120, 130, 44, DrawnPage.Green, 8).WriteAround(125, "• Live", 147, 14, true, SKColors.White));

        Assert.Equal("• Live", page.One("button").Value);
    }
}
