using PrinterApp.PrinterSim.Documents;

namespace PrinterApp.Raster.Tests;

/// <summary>Apple Raster, against bytes worked out by hand from what CUPS reads.</summary>
public sealed class UrfWriterTests
{
    [Fact]
    public void A_whole_file_is_the_one_written_by_hand()
    {
        byte[] expected =
        [
            .. "UNIRAST\0"u8, 0, 0, 0, 1,
            24, 1, 3, 4, 11, 2, 0, 0, 0, 0, 0, 0, // sRGB, long edge, normal, photographic-glossy, tray 2
            0, 0, 0, 3, 0, 0, 0, 2, 0, 0, 2, 0x58, 0, 0, 0, 0, 0, 0, 0, 0, // 3 x 2 pixels, 600 per inch
            0, 0, 1, 2, 3, 0x80, // a pixel, then white
            0, 0x80,
        ];
        var page = Pages.Urf(3, 2, RasterColorSpace.Srgb) with
        {
            Resolution = 600, Sides = Sides.TwoSidedLongEdge, Quality = RasterQuality.Normal, MediaType = "photographic-glossy", MediaPosition = 2,
        };
        Assert.Equal(expected, Pages.Write(page, [1, 2, 3, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255]));
    }

    [Theory]
    [InlineData(Sides.OneSided, 1)]
    [InlineData(Sides.TwoSidedShortEdge, 2)]
    [InlineData(Sides.TwoSidedLongEdge, 3)]
    public void Sides_have_their_own_numbers(Sides sides, int expected) =>
        Assert.Equal(expected, Pages.Write(Pages.Urf(1, 1) with { Sides = sides }, [0])[Pages.UrfStart + 2]);

    [Theory]
    [InlineData(new byte[] { 255, 255, 255 }, "0080")]
    [InlineData(new byte[] { 255, 1, 1 }, "0000FF0101")]
    [InlineData(new byte[] { 1, 2, 255 }, "00FF010280")]
    [InlineData(new byte[] { 1, 255, 2 }, "00FE01FF02")]
    public void Only_white_that_reaches_the_end_is_shortened(byte[] line, string expected) =>
        Assert.Equal(expected, Convert.ToHexString(Pages.UrfBitmap(line.Length, 1, RasterColorSpace.Sgray, line)));

    [Fact]
    public void A_colored_pixel_that_ends_with_white_bytes_is_kept_whole() =>
        Assert.Equal([0, 0, 0, 255, 255, 0x80], Pages.UrfBitmap(2, 1, RasterColorSpace.Srgb, [0, 255, 255, 255, 255, 255]));

    [Fact]
    public void Pages_without_a_known_number_can_follow_each_other()
    {
        using var output = new MemoryStream();
        var writer = new UrfWriter(output);
        for (byte page = 1; page <= 3; page++)
        {
            writer.BeginPage(Pages.Urf(2, 1));
            writer.WriteLines([page, 255], TestContext.Current.CancellationToken);
            writer.EndPage();
        }
        writer.Finish();
        Assert.Equal([[1, 255], [2, 255], [3, 255]], UrfDecoder.Decode(output.ToArray()).Select(p => p.Pixels.ToArray()));
    }

    [Fact]
    public void What_the_format_cannot_say_is_refused_or_left_to_the_printer()
    {
        var writer = new UrfWriter(Stream.Null);
        Assert.Throws<ArgumentException>(() => writer.BeginPage(Pages.Urf(1, 1, RasterColorSpace.Black)));
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.BeginPage(Pages.Urf(1, 1) with { MediaPosition = 256 }));
        Assert.Equal(0, Pages.Write(Pages.Urf(1, 1) with { MediaType = "com.vendor.special" }, [0])[Pages.UrfStart + 4]);
    }
}
