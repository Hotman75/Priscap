using PrinterApp.Documents.Drawing;
using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Imaging;

namespace PrinterApp.Documents.Tests;

public sealed class ColorTests
{
    [Fact]
    public void Every_gray_stays_the_same()
    {
        for (var v = 0; v < 256; v++) Assert.Equal(v, Luminance.Of((byte)v, (byte)v, (byte)v));
    }

    [Theory]
    [InlineData(255, 0, 0, 127)]
    [InlineData(0, 255, 0, 220)]
    [InlineData(0, 0, 255, 76)]
    [InlineData(255, 255, 0, 247)]
    public void A_color_becomes_a_gray_as_light(byte red, byte green, byte blue, byte expected) =>
        Assert.Equal(expected, Luminance.Of(red, green, blue));

    [Theory]
    [InlineData("text-embedded.pdf")]
    [InlineData("gray.png")]
    public void Gray_targets_keep_pure_black_and_pure_white(string file)
    {
        using var document = Fixture.Open(file);
        var image = document.Draw(0, 300, PixelFormat.Gray8);
        Assert.Contains((byte)0, image.Pixels.ToArray());
        Assert.Contains((byte)255, image.Pixels.ToArray());
    }

    /// <summary>Expected values computed from the published matrices of both color spaces.</summary>
    [Fact]
    public void The_color_profile_of_an_image_is_applied()
    {
        using var document = Fixture.Open("adobe-rgb.png");
        var image = document.Draw(0, 300);
        AssertNear((203, 100, 78), image.At(8, 8));
        AssertNear((0, 181, 70), image.At(24, 8));
        AssertNear((128, 128, 128), image.At(40, 8));
    }

    [Fact]
    public void The_eight_orientations_are_seen_the_same_way()
    {
        using var first = Fixture.Open("exif-1.jpg");
        var expected = first.Draw(0, 96);
        for (var orientation = 2; orientation <= 8; orientation++)
        {
            using var document = Fixture.Open($"exif-{orientation}.jpg");
            var actual = document.Draw(0, 96);
            Assert.Equal((expected.Width, expected.Height), (actual.Width, actual.Height));
            for (var y = 0; y < expected.Height; y++)
                for (var x = 0; x < expected.Width; x++) AssertNear(expected.At(x, y), actual.At(x, y), 12);
        }
    }

    private static void AssertNear((byte R, byte G, byte B) expected, (byte R, byte G, byte B) actual, int tolerance = 3)
    {
        var distance = Math.Max(Math.Abs(expected.R - actual.R), Math.Max(Math.Abs(expected.G - actual.G), Math.Abs(expected.B - actual.B)));
        Assert.True(distance <= tolerance, $"Expected {expected}, got {actual}.");
    }
}
