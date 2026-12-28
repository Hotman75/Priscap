using System.Buffers.Binary;
using System.Text;
using PrinterApp.Imaging;

namespace PrinterApp.Raster.Tests;

/// <summary>The positions are those of PWG 5102.4, table 1.</summary>
public sealed class PwgHeaderTests
{
    private static readonly byte[] White = [255];

    [Fact]
    public void A_whole_file_is_the_one_written_by_hand()
    {
        var expected = new byte[4 + 1796 + 5];
        "RaS2PwgRaster"u8.CopyTo(expected);
        foreach (var (position, value) in new Dictionary<int, byte[]>
        {
            [276] = [0, 0, 1, 0x2C], [280] = [0, 0, 1, 0x2C], // 300 pixels per inch
            [352] = [0, 0, 2, 0x53], [356] = [0, 0, 3, 0x49], // 595 x 841 points
            [372] = [0, 0, 0, 3], [376] = [0, 0, 0, 2], // 3 x 2 pixels
            [384] = [0, 0, 0, 8], [388] = [0, 0, 0, 8], [392] = [0, 0, 0, 3], [400] = [0, 0, 0, 18], [420] = [0, 0, 0, 1],
            [452] = [0, 0, 0, 1], [456] = [0, 0, 0, 1], [460] = [0, 0, 0, 1], [480] = [0, 0xFF, 0xFF, 0xFF],
            [1732] = [.. "iso_a4_210x297mm"u8],
        }) value.CopyTo(expected, 4 + position);
        // Two equal lines, two pixels of 7, one of 9.
        new byte[] { 0x01, 0x01, 7, 0x00, 9 }.CopyTo(expected, 4 + 1796);

        var page = Pages.Pwg(3, 2) with { PageSizeName = "iso_a4_210x297mm", HasLegacyImagingBox = false };
        Assert.Equal(expected, Pages.Write(page, [7, 7, 9, 7, 7, 9]));
    }

    [Fact]
    public void Every_field_is_at_its_place()
    {
        var header = Header(new()
        {
            Width = 100, Height = 1, ColorSpace = RasterColorSpace.Srgb, HorizontalResolution = 600, VerticalResolution = 1200,
            PageWidth = 612, PageHeight = 792, PageSizeName = "na_letter_8.5x11in", MediaType = "stationery", MediaColor = "white",
            MediaWeight = 80, MediaPosition = 20, IsLongEdgeFirst = true, PrintContentOptimize = "photo", RenderingIntent = "perceptual",
            Sides = Sides.TwoSidedShortEdge, Quality = RasterQuality.High, Transform = new(true, false), ImageBox = new(10, 0, 50, 1),
        }, new byte[300]);

        Assert.Equal(["PwgRaster", "white", "stationery", "photo", "perceptual", "na_letter_8.5x11in"],
            new[] { 0, 64, 128, 192, 1668, 1732 }.Select(p => Encoding.ASCII.GetString(header, p, 64).TrimEnd('\0')));
        var numbers = Enumerable.Range(0, (1604 - 256) / 4).Select(i => 256 + 4 * i)
            .Select(p => (Position: p, Value: BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(p)))).Where(n => n.Value != 0);
        Assert.Equal(
        [
            (272, 1), (276, 600), (280, 1200), (292, 612), (296, 792), (308, 1), (324, 20), (328, 80), (352, 612), (356, 792), (368, 1),
            (372, 100), (376, 1), (384, 8), (388, 24), (392, 300), (400, 19), (420, 3), (452, 1), (456, -1), (460, 1),
            (464, 10), (472, 60), (476, 1), (480, 0xFFFFFF), (484, 5),
        ], numbers);
    }

    [Theory] // PWG 5102.4, table 10
    [InlineData(Sides.OneSided, 0, 0)]
    [InlineData(Sides.TwoSidedLongEdge, 1, 0)]
    [InlineData(Sides.TwoSidedShortEdge, 1, 1)]
    public void Sides_are_written_as_duplex_and_tumble(Sides sides, int duplex, int tumble)
    {
        var header = Header(Pages.Pwg(1, 1) with { Sides = sides }, White);
        Assert.Equal((duplex, tumble), (header[275], header[371]));
    }

    [Fact]
    public void Text_that_does_not_fit_is_refused_and_leaves_the_writer_usable()
    {
        using var output = new MemoryStream();
        var writer = new PwgRasterWriter(output);
        Header(Pages.Pwg(1, 1) with { MediaType = new('a', 63) }, White);
        foreach (var text in new[] { new string('a', 64), "caf\u00e9", "a\0b" })
            Assert.Throws<ArgumentException>(() => writer.BeginPage(Pages.Pwg(1, 1) with { MediaType = text }));
        writer.BeginPage(Pages.Pwg(1, 1));
        Assert.Equal(1, writer.PageCount);
    }

    [Fact]
    public void Impossible_pages_are_refused()
    {
        var writer = new PwgRasterWriter(Stream.Null);
        var page = Pages.Pwg(10, 10);
        foreach (var wrong in new[]
        {
            page with { Width = 0 }, page with { Width = RasterWriter.MaximumWidth + 1 }, page with { Height = -1 }, page with { HorizontalResolution = 0 },
            page with { ColorSpace = (RasterColorSpace)20 }, page with { ImageBox = new PixelRectangle(5, 0, 6, 10) },
        }) Assert.ThrowsAny<ArgumentException>(() => writer.BeginPage(wrong));
    }

    private static byte[] Header(PwgPageHeader page, byte[] pixels) => Pages.Write(page, pixels)[Pages.PwgStart..(Pages.PwgStart + Pages.PwgHeader)];
}
