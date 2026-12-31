using PrinterApp.WebPages.Shapes;
using PrinterApp.WebPages.Sheets;
using PrinterApp.WebPages.Tests.Tools;

namespace PrinterApp.WebPages.Tests;

/// <summary>What a photo touches, or almost.</summary>
public sealed class PhotoEdgeTests
{
    private const string Sentence = "The library opens again after six months of works";

    [Theory]
    [InlineData(180, 0)]
    [InlineData(180, 1)]
    [InlineData(180, 2)]
    [InlineData(180, 4)]
    [InlineData(180, 8)]
    [InlineData(120, 2)]
    public void A_photo_in_a_frame_is_shown(double top, double gap)
    {
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 60)
            .Photo(60, top, 300, 200).Frame(60 - gap, top - gap, 300 + 2 * gap, 240 + 2 * gap).Write("The garden", 80, top + 226));

        AssertIsPhoto(page.One("img"));
        Assert.Contains("The garden", page.One("body").Value, StringComparison.Ordinal);
    }

    [Fact]
    public void A_photo_in_a_cell_is_shown()
    {
        var page = new WrittenPage(new DrawnPage().Lines([60, 366, 734], [100, 306, 340]).Photo(63, 103, 300, 200)
            .Write("The garden", 380, 130).Write("Place", 72, 328).Write("North", 380, 328));

        Assert.Single(page.All("table"));
        AssertIsPhoto(Assert.Single(page.All("td").Concat(page.All("th")).SelectMany(c => c.Descendants("img"))));
    }

    /// <summary>A line that starts in the photo goes under the texts beside it.</summary>
    [Fact]
    public void A_line_that_touches_a_photo_does_not_make_it_hold_the_texts_beside_it()
    {
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 60).Photo(60, 120, 300, 200).Fill(355, 220, 379, 1.4, DrawnPage.Line)
            .Write("Opened in the spring", 400, 160).Write("Closed on Monday", 400, 270));

        AssertIsPhoto(page.One("img"));
        Assert.Contains("Opened in the spring", page.One("body").Value, StringComparison.Ordinal);
        Assert.Contains("Closed on Monday", page.One("body").Value, StringComparison.Ordinal);
        Assert.Single(page.All("hr"));
    }

    /// <summary>Letters with a shadow look like a photo, until they are read.</summary>
    [Fact]
    public void The_shadow_beside_a_title_is_not_a_line_of_the_page()
    {
        var drawn = new DrawnPage(794, 300).Photo(96, 198, 172, 48).Fill(87, 200, 1.4, 44, DrawnPage.Line).Fill(87, 220, 10, 1.4, DrawnPage.Line).Write("TITLE", 100, 244, 61);
        using var document = new DrawnDocument(drawn);
        var cancellation = TestContext.Current.CancellationToken;
        var sheet = SheetReader.Read(document, 0, drawn.Words, cancellation);

        Assert.DoesNotContain(ShapeFinder.Find(sheet, SheetViews.Of(sheet, cancellation), cancellation), s => s is Rule { IsUpright: true });
    }

    /// <summary>What is not a straight line has a picture of its own.</summary>
    [Fact]
    public void A_stroke_that_touches_a_photo_does_not_make_it_hold_the_texts_beside_it()
    {
        var drawn = new DrawnPage().Write(Sentence, 60, 60).Photo(60, 120, 300, 200).Write("Opened in the spring", 400, 160).Write("Closed on Monday", 400, 300);
        for (var x = 350.0; x < 730; x += 0.5) drawn.Dot(x, 220 + 20 * Math.Sin(x / 40), 0.9);
        var page = new WrittenPage(drawn);

        Assert.Equal(2, page.All("img").Count);
        AssertIsPhoto(page.All("img")[0]);
        Assert.Contains("Opened in the spring", page.One("body").Value, StringComparison.Ordinal);
        Assert.Contains("Closed on Monday", page.One("body").Value, StringComparison.Ordinal);
    }

    private static void AssertIsPhoto(System.Xml.Linq.XElement image)
    {
        Assert.InRange(double.Parse(WrittenPage.Attribute(image, "width")!, System.Globalization.CultureInfo.InvariantCulture), 294, 314);
        Assert.InRange(double.Parse(WrittenPage.Attribute(image, "height")!, System.Globalization.CultureInfo.InvariantCulture), 194, 214);
    }
}
