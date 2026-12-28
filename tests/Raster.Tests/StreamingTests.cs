using PrinterApp.PrinterSim.Documents;

namespace PrinterApp.Raster.Tests;

/// <summary>Pages given by bands, read back by the decoders of the simulator.</summary>
public sealed class StreamingTests
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    public static TheoryData<int, int, RasterColorSpace> Shapes => new()
    {
        { 1, 1, RasterColorSpace.Sgray }, { 1, 700, RasterColorSpace.Srgb }, { 128, 3, RasterColorSpace.Sgray },
        { 129, 257, RasterColorSpace.Srgb }, { 1031, 300, RasterColorSpace.Sgray }, { 1031, 300, RasterColorSpace.Srgb },
        { RasterWriter.MaximumWidth, 2, RasterColorSpace.Srgb },
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void Any_page_is_read_back_identical_whatever_the_bands(int width, int height, RasterColorSpace colorSpace)
    {
        var stride = width * (colorSpace == RasterColorSpace.Srgb ? 3 : 1);
        foreach (var pixels in new[] { Pages.Noise(stride * height, 1), Pages.Patches(stride * height, 2), Blank(stride * height) })
        {
            var pwg = Pages.Write(Pages.Pwg(width, height, colorSpace), pixels);
            var urf = Pages.Write(Pages.Urf(width, height, colorSpace), pixels);
            foreach (var band in new[] { 1, 7, 256 })
            {
                Assert.True(pwg.AsSpan().SequenceEqual(Pages.Write(Pages.Pwg(width, height, colorSpace), pixels, band)));
                Assert.True(urf.AsSpan().SequenceEqual(Pages.Write(Pages.Urf(width, height, colorSpace), pixels, band)));
            }
            foreach (var page in new[] { Assert.Single(PwgRasterDecoder.Decode(pwg)), Assert.Single(UrfDecoder.Decode(urf)) })
            {
                Assert.Equal((width, height, 300, (int)colorSpace), (page.Width, page.Height, page.HorizontalResolution, page.ColorSpace));
                Assert.True(page.Pixels.Span.SequenceEqual(pixels));
            }
        }
    }

    [Fact]
    public void Equal_lines_are_grouped_from_one_band_to_the_next()
    {
        using var output = new MemoryStream();
        var writer = new PwgRasterWriter(output);
        writer.BeginPage(Pages.Pwg(2, 4));
        foreach (var band in new byte[][] { [1, 1], [1, 1, 1, 1], [1, 2] }) writer.WriteLines(band, Stop);
        writer.EndPage();
        Assert.Equal([2, 1, 1, 0, 255, 1, 2], output.ToArray()[(Pages.PwgStart + Pages.PwgHeader)..]);
    }

    [Fact]
    public void Equal_lines_are_never_grouped_from_one_page_to_the_next()
    {
        using var output = new MemoryStream();
        var writer = new PwgRasterWriter(output, totalPages: 2);
        for (var page = 0; page < 2; page++)
        {
            writer.BeginPage(Pages.Pwg(3, 2));
            writer.WriteLines(new byte[6], Stop);
            writer.EndPage();
        }
        writer.Finish();
        Assert.Equal(Pages.PwgStart + 2 * (Pages.PwgHeader + 3), output.Length);
        Assert.Equal(2, PwgRasterDecoder.Decode(output.ToArray()).Count);
    }

    [Fact]
    public void A_blank_A4_page_weighs_almost_nothing()
    {
        var pixels = Blank(2480 * 3 * 3507);
        Assert.Equal(14 * (1 + 20 * 4), Pages.PwgBitmap(2480, 3507, RasterColorSpace.Srgb, pixels).Length);
        Assert.Equal(14 * 2, Pages.UrfBitmap(2480, 3507, RasterColorSpace.Srgb, pixels).Length);
    }

    [Fact]
    public void A_wrong_number_of_lines_is_an_error_that_says_so()
    {
        var writer = new PwgRasterWriter(Stream.Null);
        writer.BeginPage(Pages.Pwg(2, 3));
        writer.WriteLines(new byte[4], Stop);
        Assert.Equal("The page has 3 lines, but 2 were written.", Assert.Throws<InvalidOperationException>(writer.EndPage).Message);
        Assert.Throws<ArgumentException>(() => writer.WriteLines(new byte[3], Stop));
        Assert.Throws<InvalidOperationException>(() => writer.WriteLines(new byte[4], Stop));
        Assert.Throws<InvalidOperationException>(() => writer.BeginPage(Pages.Pwg(2, 3)));
        Assert.Throws<InvalidOperationException>(writer.Finish);
        writer.WriteLines(new byte[2], Stop);
        writer.EndPage();
        Assert.Throws<InvalidOperationException>(writer.EndPage);
        Assert.Throws<InvalidOperationException>(() => writer.WriteLines(new byte[2], Stop));
        writer.Finish();
    }

    [Fact]
    public void A_wrong_number_of_pages_is_an_error()
    {
        Assert.Throws<InvalidOperationException>(new PwgRasterWriter(Stream.Null).Finish);
        var writer = new UrfWriter(Stream.Null, totalPages: 2);
        for (var page = 0; page < 2; page++)
        {
            writer.BeginPage(Pages.Urf(1, 1));
            writer.WriteLines([0], Stop);
            writer.EndPage();
            if (page == 0) Assert.Throws<InvalidOperationException>(writer.Finish);
        }
        writer.Finish();
        Assert.Throws<InvalidOperationException>(() => writer.BeginPage(Pages.Urf(1, 1)));
    }

    [Fact]
    public void Cancelling_between_two_bands_writes_nothing_more()
    {
        using var output = new MemoryStream();
        using var cancellation = new CancellationTokenSource();
        var writer = new PwgRasterWriter(output);
        writer.BeginPage(Pages.Pwg(1000, 200));
        writer.WriteLines(Pages.Noise(100_000, 3), cancellation.Token);
        var written = output.Length;
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => writer.WriteLines(Pages.Noise(100_000, 4), cancellation.Token));
        Assert.Equal(written, output.Length);
    }

    [Fact]
    public void Memory_does_not_grow_with_the_lines()
    {
        const int Stride = 2480 * 3;
        var band = Pages.Noise(Stride * 16, 5);
        var writer = new PwgRasterWriter(Stream.Null);
        WritePage(); // creates the buffers
        var before = GC.GetAllocatedBytesForCurrentThread();
        WritePage();
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1000); // the header, not 3200 lines

        void WritePage()
        {
            writer.BeginPage(Pages.Pwg(2480, 3200, RasterColorSpace.Srgb));
            for (var i = 0; i < 200; i++) writer.WriteLines(band, Stop);
            writer.EndPage();
        }
    }

    private static byte[] Blank(int length) => Enumerable.Repeat((byte)255, length).ToArray();
}
