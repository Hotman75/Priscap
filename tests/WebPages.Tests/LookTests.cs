using System.Globalization;
using PrinterApp.WebPages.Letters;
using PrinterApp.WebPages.Shapes;
using PrinterApp.WebPages.Sheets;
using PrinterApp.WebPages.Tests.Tools;
using SkiaSharp;

namespace PrinterApp.WebPages.Tests;

/// <summary>Colors and letters look as they did before the scan.</summary>
public sealed class LookTests
{
    private const string Sentence = "The library opens again after six months of works";

    /// <summary>A page without any black must not have its darkest color taken for black.</summary>
    [Fact]
    public void A_color_is_not_made_darker()
    {
        var page = new WrittenPage(new DrawnPage().Fill(0, 0, 794, 200, new(40, 100, 160)).Write("Season", 60, 110, 30, true, SKColors.White).Write(Sentence, 60, 260, color: new(40, 100, 160)));

        var (red, green, blue) = Color(page.Style(page.One("header"), "background")!);
        // The paper, that is a little gray, is made white: the colors get as much lighter.
        Assert.InRange(red, 25, 55);
        Assert.InRange(green, 92, 116);
        Assert.InRange(blue, 155, 179);
    }

    [Fact]
    public void A_colored_paper_keeps_its_color()
    {
        var page = new WrittenPage(new DrawnPage { Paper = new(250, 240, 215) }.Write(Sentence, 60, 100));

        var (red, green, blue) = Color(page.Style(page.One("body"), "background") ?? page.Style(page.One("main"), "background")!);
        Assert.True(red - blue > 18);
        Assert.InRange(green, blue, red);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.5)]
    public void Blurred_letters_are_not_bold_ones(double blur)
    {
        var drawn = new DrawnPage { Blur = blur }.Write("The heading of the page", 60, 80, 14, true);
        for (var i = 0; i < 8; i++) drawn.Write($"{Sentence} {i}", 60, 120 + i * 30, 13);
        var page = new WrittenPage(drawn);

        Assert.True(IsBold(page, page.With("The heading of the page")));
        for (var i = 0; i < 8; i++) Assert.False(IsBold(page, page.With($"{Sentence} {i}")));
    }

    /// <summary>In some fonts, blurred letters look more like bold ones than like sharp ones: the models are blurred as much.</summary>
    [Theory]
    [InlineData(0, 0, 0.2)]
    [InlineData(0.5, 0.3, 0.6)]
    public void The_blur_of_a_scan_is_measured(double blur, double least, double most)
    {
        var stop = TestContext.Current.CancellationToken;
        var drawn = new DrawnPage { Blur = blur };
        for (var i = 0; i < 8; i++) drawn.Write($"{Sentence} {i}", 60, 120 + i * 30, 13);
        using var document = new DrawnDocument(drawn);
        var sheet = SheetReader.Read(document, 0, drawn.Words, stop);
        var segments = SegmentBuilder.Build(WordFinder.See(sheet, sheet.Words, [], stop));

        Assert.InRange(PageBlur.Find(WebFont.Installed, segments, stop), least, most);
    }

    [Fact]
    public void Leaning_letters_are_italic()
    {
        var page = new WrittenPage(new DrawnPage().Write("A path along the river", 60, 100, 18, isItalic: true).Write(Sentence, 60, 160));

        Assert.Equal("italic", page.Style(page.With("A path along the river"), "font-style"));
        Assert.Null(page.Style(page.With(Sentence), "font-style"));
    }

    /// <summary>The shadow goes out of the letters: it is neither their color, nor a picture beside them.</summary>
    [Fact]
    public void A_white_title_with_a_shadow_is_written_once_and_in_white()
    {
        var drawn = new DrawnPage().Fade(0, 0, 794, 240, new(60, 140, 210), new(20, 90, 150));
        const string title = "WALKING";
        drawn.Shade(title, 60, 140, 60).Write(title, 60, 140, 60, true, SKColors.White).Write(Sentence, 60, 300);
        var page = new WrittenPage(drawn);

        Assert.Equal("#fff", page.Style(page.With(title), "color"));
        Assert.Empty(page.All("img"));
    }

    /// <summary>A shadow goes farther out of large letters: what is found there is still them.</summary>
    [Theory]
    [InlineData(45, true)]
    [InlineData(12, false)]
    public void What_goes_a_little_out_of_large_letters_is_not_a_picture(double height, bool isLetters)
    {
        var word = new Box(100, 100, 200, height);

        Assert.Equal(isLetters, ReadShapes.IsLetters(new Photo(Box.Between(92, 92, 308, word.Bottom + 9)), [new("Walking", word)]));
    }

    /// <summary>What was read is corrected only where the ink itself shows another sign.</summary>
    [Theory]
    [InlineData("16 €", "16 C", "16 €")]
    [InlineData("16 €", "16 c", "16 €")]
    [InlineData("16 C", "16 C", "16 C")]
    [InlineData("16 c", "16 c", "16 c")]
    [InlineData("N° 118", "NO 118", "N° 118")]
    [InlineData("NO 118", "NO 118", "NO 118")]
    [InlineData("No 118", "No 118", "No 118")]
    [InlineData("vitamin €", "vitamin C", "vitamin C")]
    [InlineData("n° 58", "no 58", "n° 58")]
    [InlineData("no 58", "no 58", "no 58")]
    [InlineData("180 °C", "180 oc", "180 °C")]
    [InlineData("180 °C", "180 OC", "180 °C")]
    [InlineData("180 oc", "180 oc", "180 oc")]
    public void A_sign_taken_for_a_letter_is_put_right(string drawn, string read, string expected)
    {
        foreach (var blur in new[] { 0, 0.5 })
        {
            var page = new WrittenPage(new DrawnPage { Blur = blur }.Write(Sentence, 60, 100).Write(drawn, 60, 160, 16, read: read));

            Assert.Equal(expected, page.With(expected).Value);
        }
    }

    private static bool IsBold(WrittenPage page, System.Xml.Linq.XElement element) => page.Style(element, "font-weight") is "700" or "bold";

    private static (int Red, int Green, int Blue) Color(string color)
    {
        var digits = color.Length == 4 ? string.Concat(color[1..].Select(c => $"{c}{c}")) : color[1..];
        var number = int.Parse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return (number >> 16, number >> 8 & 255, number & 255);
    }
}
