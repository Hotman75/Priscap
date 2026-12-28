using PrinterApp.Documents.Tests.Tools;

namespace PrinterApp.Documents.Tests;

/// <summary>Fonts which are not in the file come from the computer: their exact shape cannot be a reference.</summary>
public sealed class StandardFontTests
{
    [Fact]
    public void Text_without_its_font_is_drawn_all_the_same()
    {
        using var document = Fixture.Open("text-standard.pdf");
        var image = document.Draw(0, 96);
        var dark = 0;
        for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
                if (image.At(x, y).G < 100) dark++;
        Assert.InRange(dark, image.Width * image.Height / 200, image.Width * image.Height / 4);
    }
}
