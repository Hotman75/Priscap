using PrinterApp.WebPages.Tests.Tools;

namespace PrinterApp.WebPages.Tests;

/// <summary>What reading leaves of a name that a signature crosses.</summary>
public sealed class SignatureTests
{
    private const string Sentence = "The library opens again after six months of works";

    /// <summary>The name, whose first letters the signature hides.</summary>
    [Theory]
    [InlineData("ple")]
    [InlineData("mple")]
    public void The_last_letters_of_a_name_are_not_a_word(string rest)
    {
        const string Name = "Sample";
        var cut = 440 + DrawnPage.Measure(Name[..^rest.Length]);
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 100)
            .Write(Name[..^rest.Length], 440, 200, read: "").Write(rest, cut, 200).Sign(380, 195, cut - 380, 60));

        Assert.Equal(Sentence, page.One("body").Value.Trim());
        // The picture shows the end of the name too.
        Assert.True(double.Parse(WrittenPage.Attribute(page.One("img"), "width")!, System.Globalization.CultureInfo.InvariantCulture) >= cut + DrawnPage.Measure(rest) - 384);
    }

    /// <summary>Its loops look like a small photo, which alone would hide that the rest is missing.</summary>
    [Theory]
    [InlineData(1.76, 1.4, 15.7, 144)]
    [InlineData(1.87, 1.12, 12.1, 144)]
    public void A_signature_with_close_loops_is_one_picture(double loops, double waves, double high, double wide)
    {
        var drawn = new DrawnPage().Write(Sentence, 60, 100).Write("Mary", 430, 232).Write("Sample", 470, 232);
        for (var t = 0.0; t < 30; t += 0.03) drawn.Dot(400 + t * 4.2 + Math.Sin(t * loops * 1.7) * 9, 225 + Math.Sin(t * loops) * high + Math.Cos(t * waves) * 9, 1);
        var page = new WrittenPage(drawn);

        Assert.True(double.Parse(WrittenPage.Attribute(page.One("img"), "width")!, System.Globalization.CultureInfo.InvariantCulture) >= wide - 8);
    }

    [Fact]
    public void A_name_that_was_read_whole_stays_a_text_beside_a_signature()
    {
        var page = new WrittenPage(new DrawnPage().Write(Sentence, 60, 100).Write("Mary Sample", 440, 200).Sign(440 + DrawnPage.Measure("Mary Sample") + 8, 195, 120, 60));

        Assert.Contains("Mary Sample", page.One("body").Value, StringComparison.Ordinal);
        Assert.Single(page.All("img"));
    }
}
