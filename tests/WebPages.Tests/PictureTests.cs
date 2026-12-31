using PrinterApp.WebPages.Tests.Tools;
using SkiaSharp;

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

    [Theory]
    [InlineData(100, 150, 300, 200)]
    [InlineData(0, 0, 794, 560)]
    public void A_photo_alone_on_its_page_is_shown(double x, double y, double wide, double high)
    {
        var page = new WrittenPage(new DrawnPage().Photo(x, y, wide, high));

        var width = double.Parse(WrittenPage.Attribute(page.One("img"), "width")!, System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(width, wide * 0.97, wide * 1.03);
    }

    /// <summary>The lightest color of a photo is not a paper that has to become white.</summary>
    [Fact]
    public void A_photo_from_side_to_side_keeps_its_colors()
    {
        // Grays of all kinds, none lighter than 200.
        var photo = new DrawnPage();
        for (var i = 0; i < 28; i++)
        {
            for (var j = 0; j < 20; j++)
            {
                var gray = (byte)(60 + (i * 5 + j * 47) % 141);
                photo.Fill(i * 29, j * 28, 29, 28, new(gray, gray, gray));
            }
        }

        var page = new WrittenPage(photo);

        using var shown = SKBitmap.Decode(Convert.FromBase64String(WrittenPage.Attribute(page.One("img"), "src")!.Split(',')[1]));
        Assert.InRange(shown.Pixels.Max(p => p.Green), 190, 215);
    }

    [Fact]
    public void The_eyes_of_a_drawing_are_not_written_as_letters()
    {
        var page = new WrittenPage(new DrawnPage().Frame(150, 150, 300, 300, 140).Write("O", 240, 280, 24).Write("O", 340, 280, 24));

        Assert.NotEmpty(page.All("img"));
        Assert.Equal("", page.Root.Element("body")!.Value.Trim());
    }

    [Fact]
    public void A_drawing_in_light_pencil_is_shown()
    {
        var pencil = new SKColor(200, 200, 200);
        var page = new WrittenPage(new DrawnPage().Fill(200, 100, 2, 200, pencil).Fill(140, 180, 130, 2, pencil).Dot(201, 80, 9, pencil));

        Assert.InRange(double.Parse(WrittenPage.Attribute(page.One("img"), "width")!, System.Globalization.CultureInfo.InvariantCulture), 130, 160);
    }

    [Fact]
    public void A_blank_page_has_no_picture() => Assert.Empty(new WrittenPage(new DrawnPage()).All("img"));

    [Fact]
    public void A_photo_is_shown_next_to_a_page_of_text()
    {
        var page = new WrittenPage(new DrawnPage().Write("A text on the first page", 60, 80), new DrawnPage().Photo(60, 120, 300, 200));

        Assert.NotNull(page.With("A text on the first page"));
        Assert.Single(page.All("img"));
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
