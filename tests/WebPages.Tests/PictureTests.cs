using PrinterApp.WebPages.Tests.Tools;

namespace PrinterApp.WebPages.Tests;

public sealed class PictureTests
{
    [Fact]
    public void A_photo_stays_a_picture_inside_of_the_file()
    {
        var page = new WrittenPage(new DrawnPage().Write("A text above the picture", 60, 80).Photo(60, 120, 300, 200));

        var image = page.One("img");
        Assert.StartsWith("data:image/jpeg;base64,", WrittenPage.Attribute(image, "src"), StringComparison.Ordinal);
        Assert.InRange(double.Parse(WrittenPage.Attribute(image, "width")!, System.Globalization.CultureInfo.InvariantCulture), 292, 308);
        Assert.Equal("100%", page.Style(image, "width"));
        // Two pixels for each CSS pixel, and no more.
        Assert.InRange(ReadWidth(Convert.FromBase64String(WrittenPage.Attribute(image, "src")!["data:image/jpeg;base64,".Length..])), 560, 620);
    }

    [Fact]
    public void Colors_that_change_evenly_are_a_gradient_and_not_a_picture()
    {
        var page = new WrittenPage(new DrawnPage()
            .Fade(60, 60, 400, 300, new(250, 235, 210), new(240, 180, 110)).Write("Good to know", 90, 100, 20, true).Write("Market on Thursday morning", 90, 140));

        Assert.Empty(page.All("img"));
        Assert.StartsWith("linear-gradient(to bottom,#", page.Style(page.With("Good to know").Parent!, "background"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_slight_gradient_is_not_cut_into_stripes()
    {
        var page = new WrittenPage(new DrawnPage()
            .Fade(60, 60, 400, 300, new(249, 233, 207), new(246, 222, 188)).Write("Good to know", 90, 100, 20, true).Write("Market on Thursday morning", 90, 140));

        Assert.Single(page.All("div"), d => page.Style(d, "background") is not null);
        Assert.StartsWith("linear-gradient(", page.Style(page.With("Good to know").Parent!, "background"), StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_color_keeps_its_place()
    {
        var page = new WrittenPage(new DrawnPage().Fill(60, 60, 300, 90, DrawnPage.Green).Write("A text under it", 60, 200));

        var area = Assert.Single(page.All("div"), d => page.Style(d, "background") is not null);
        Assert.InRange(page.Size(area, "min-height"), 88, 93);
    }

    /// <summary>From the header of a JPEG file.</summary>
    private static int ReadWidth(byte[] file)
    {
        var i = 2;
        while (file[i + 1] is not (0xC0 or 0xC1 or 0xC2)) i += 2 + file[i + 2] * 256 + file[i + 3];
        return file[i + 7] * 256 + file[i + 8];
    }

    /// <summary>Its dashes are often read as figures.</summary>
    [Fact]
    public void A_frame_of_dashes_is_drawn_and_not_read()
    {
        var drawn = new DrawnPage().Write("A text above the frame", 60, 80).Dashes(60, 120, 400, 90).Write("Keep it in a cool place", 80, 170);
        for (var i = 0; i < 6; i++) drawn.Write("-", 70 + i * 10, 125, color: new(244, 244, 244), read: "1");
        var page = new WrittenPage(drawn);

        var frame = Assert.Single(page.Root.Descendants(), e => page.Style(e, "border")?.Contains("dashed", StringComparison.Ordinal) == true);
        Assert.Equal("Keep it in a cool place", frame.Value.Trim());
        Assert.DoesNotContain("1", page.One("body").Value, StringComparison.Ordinal);
        Assert.Empty(page.All("img"));
    }

    /// <summary>The grain of a printed picture has more than a hundred thousand dots.</summary>
    [Fact]
    public void The_dots_of_a_printed_grain_are_followed_in_little_time()
    {
        Box[] dots = [.. Enumerable.Range(0, 150_000).Select(i => new Box(i % 500 * 4, i / 500 * 4, 2, 2))];
        var time = System.Diagnostics.Stopwatch.StartNew();
        var lines = new Shapes.EvenSteps(14, 8).Level(dots, TestContext.Current.CancellationToken).ToArray();

        Assert.Equal(300, lines.Length);
        Assert.All(lines, l => Assert.Equal(500, l.Count));
        // One second is usual. Comparing each dot with all the others takes minutes.
        Assert.InRange(time.Elapsed.TotalSeconds, 0, 20);
    }
}
