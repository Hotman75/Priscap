using System.Text.RegularExpressions;
using System.Xml.Linq;
using PrinterApp.Documents;
using PrinterApp.WebPages.Letters;
using PrinterApp.WebPages.Tests.Tools;

namespace PrinterApp.WebPages.Tests;

/// <summary>The file itself, whatever is on the pages.</summary>
public sealed partial class FileTests
{
    private static DrawnPage Form() => new DrawnPage().Write("Town", 60, 90).Frame(60, 100, 320, 38, 4).Write("Thank you for your answer", 60, 180);

    [Fact]
    public void What_is_read_is_a_text_and_never_a_tag()
    {
        const string text = "<script>alert(\"1\")</script> Tom & Jerry's";
        var page = new WrittenPage(new DrawnPage().Write(text, 60, 90).Write("<b>", 60, 130).Frame(60, 140, 320, 38, 4));

        Assert.Equal(text, page.With(text).Value);
        Assert.Empty(page.All("script"));
        Assert.Contains("&lt;script&gt;", page.Html, StringComparison.Ordinal);
        Assert.Contains("Tom &amp; Jerry", page.Html, StringComparison.Ordinal);
        Assert.Contains("<title>A &lt;title&gt; &amp; more</title>", page.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void Several_pages_share_one_file_and_no_name()
    {
        var page = new WrittenPage(Form(), Form());

        Assert.Equal(2, page.One("main").Elements("section").Count());
        Assert.Equal(["town", "town-2"], page.All("input").Select(i => WrittenPage.Attribute(i, "id")));
        var ids = page.Root.Descendants().Attributes("id").Select(a => a.Value).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
        // The same look is written once.
        Assert.Single(page.All("input").Select(i => WrittenPage.Attribute(i, "class")).Distinct());
    }

    [Fact]
    public void Nothing_runs_and_nothing_is_fetched()
    {
        var page = new WrittenPage(Form().Photo(60, 240, 300, 200));

        Assert.StartsWith("<!DOCTYPE html", page.Html, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', page.Html);
        Assert.DoesNotContain("://", page.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("url(", page.Html, StringComparison.Ordinal);
        Assert.DoesNotContain(page.Root.Descendants(), e => e.Name.LocalName is "script" or "link" or "iframe" or "object" or "base");
        Assert.DoesNotContain(page.Root.Descendants().Attributes(), a => a.Name.LocalName.StartsWith("on", StringComparison.Ordinal) || a.Name.LocalName is "action");
        Assert.All(page.Root.Descendants().Attributes("src"), a => Assert.StartsWith("data:", a.Value, StringComparison.Ordinal));
        // Left open, one of these would swallow the rest of the page.
        Assert.DoesNotMatch(SelfClosed(), page.Html);
    }

    [Theory]
    [InlineData(794, 1123)]
    [InlineData(20, 20)]
    [InlineData(3, 900)]
    [InlineData(6000, 9000)]
    public void A_blank_page_is_an_empty_page(double width, double height)
    {
        var page = new WrittenPage(new DrawnPage(width, height));

        Assert.Equal("", page.One("body").Value.Trim());
        Assert.Empty(page.All("img"));
    }

    [Fact]
    public void A_page_without_a_word_keeps_its_shapes()
    {
        var page = new WrittenPage(new DrawnPage(794, 1123).Photo(60, 60, 300, 200).Fill(0, 1023, 794, 100, DrawnPage.Green));

        Assert.Single(page.All("img"));
        Assert.InRange(page.Size(page.One("footer"), "min-height"), 98, 103);
    }

    [Fact]
    public void A_large_poster_is_read_as_a_page()
    {
        var page = new WrittenPage(new DrawnPage(3000, 4000).Write("Summer party", 300, 500, 200, true).Write("Everybody is welcome in the garden", 300, 800, 90));

        Assert.Contains("Summer party", page.One("body").Value, StringComparison.Ordinal);
        Assert.Contains("Everybody is welcome in the garden", page.One("body").Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Words_of_any_writing_are_kept()
    {
        var page = new WrittenPage(new DrawnPage().Write("Привет мир", 60, 90).Write("今日は 良い", 60, 130).Write("Γειά σου", 60, 170));

        foreach (var text in new[] { "Привет мир", "Γειά σου" }) Assert.Contains(text, page.One("body").Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Signs_that_no_file_can_hold_are_left_out()
    {
        var page = new WrittenPage(new DrawnPage().Write("Garden", 60, 90, read: "Gar\u0001den\uffff"));

        Assert.Equal("Garden", page.One("body").Value.Trim());
    }

    /// <summary>A reader may give a half of a character that takes two places.</summary>
    [Fact]
    public void A_half_character_does_not_stop_the_page()
    {
        var page = new WrittenPage(new DrawnPage().Write("Town", 60, 90, read: "To\ud83dwn").Frame(60, 100, 320, 38, 4));

        Assert.Equal("To\ufffdwn", page.One("label").Value);
        Assert.Equal("to-wn", WrittenPage.Attribute(page.One("input"), "id"));
    }

    [Fact]
    public void A_computer_without_the_usual_fonts_still_has_one()
    {
        var font = Assert.Single(WebFont.Load(["No such font"]));

        Assert.Contains("sans-serif", font.Families, StringComparison.Ordinal);
        Assert.NotNull(font.Regular);
        Assert.NotEmpty(WebFont.Installed);
    }

    [Fact]
    public void It_stops_when_asked_to_and_writes_nothing()
    {
        using var stop = new CancellationTokenSource();
        using var document = new DrawnDocument(Form()) { Drawing = stop.Cancel };
        var file = new MemoryStream();

        Assert.ThrowsAny<OperationCanceledException>(() =>
            WebPageExporter.Write(document, [Form().Words], new ThreeReadings(), "en", new("Title", "en"), file, cancellation: stop.Token));
        Assert.Equal(0, file.Length);
    }

    [Fact]
    public void Each_page_needs_its_words()
    {
        using var document = new DrawnDocument(Form());

        Assert.Throws<ArgumentException>(() =>
            WebPageExporter.Write(document, new IReadOnlyList<PageWord>[2], new ThreeReadings(), "en", new("Title", "en"), Stream.Null, cancellation: TestContext.Current.CancellationToken));
    }

    [GeneratedRegex("<(div|p|a|td|th|li|textarea|button|label|span|section|main|title) ?[^>]*/>")]
    private static partial Regex SelfClosed();
}
