using System.Net;
using System.Text;
using PrinterApp.PrinterSim.Imaging;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>A scan gives the test pattern.</summary>
public sealed class ScanningTests : SimulatorTest
{
    private const string Feeder = "Feeder";

    private ScanClient Generic => new(Http, Simulator.Scanner.Address);

    private ScanClient Hp => new(Http, Simulator.Hp.Address);

    /// <summary>The pattern itself, without the code that scans it.</summary>
    private static PixelImage Pattern(int page, int left, int top, int width, int height)
    {
        var pixels = new byte[width * height * 3];
        for (var i = 0; i < width * height; i++)
            (pixels[3 * i], pixels[3 * i + 1], pixels[3 * i + 2]) = TestPattern.Pixel(page, left + i % width, top + i / width);
        return new(width, height, 3, pixels);
    }

    private static PixelImage ToGray(PixelImage image)
    {
        var source = image.Pixels.ToArray();
        return new(image.Width, image.Height, 1,
            source.Chunk(3).Select(p => (byte)Math.Floor(0.299m * p[0] + 0.587m * p[1] + 0.114m * p[2] + 0.5m)).ToArray());
    }

    [Fact]
    public async Task A_scan_without_loss_is_identical_to_the_pattern()
    {
        var scan = await Generic.StartAsync(new ScanRequest().ToXml());
        var (status, type, data) = await Generic.NextAsync(scan);
        Assert.Equal((HttpStatusCode.OK, "image/png"), (status, type));
        ImageCompare.AssertSame(Pattern(1, 0, 0, 2550, 3508), PngReader.Read(data));
        Assert.Equal(HttpStatusCode.NotFound, (await Generic.NextAsync(scan)).Status);
        Assert.Equal("Completed", (await Generic.StatusAsync()).Job);
    }

    [Fact]
    public async Task A_part_of_the_page_can_be_scanned_in_gray()
    {
        var request = new ScanRequest { X = "1400", Y = "650", Width = "800", Height = "500", Mode = "Grayscale8" };
        var (_, _, data) = await Generic.NextAsync(await Generic.StartAsync(request.ToXml()));
        ImageCompare.AssertSame(ToGray(Pattern(1, 1400, 650, 800, 500)), PngReader.Read(data));
    }

    [Fact]
    public async Task A_lower_resolution_averages_the_pixels()
    {
        var request = new ScanRequest { X = "1500", Y = "700", Width = "600", Height = "400", Resolution = "150" };
        var (_, _, data) = await Generic.NextAsync(await Generic.StartAsync(request.ToXml()));
        var scanned = PngReader.Read(data);
        Assert.Equal((300, 200), (scanned.Width, scanned.Height));
        var source = Pattern(1, 1500, 700, 600, 400).Pixels.ToArray();
        for (var i = 0; i < 300 * 200 * 3; i++)
        {
            var (x, y, channel) = (i / 3 % 300, i / 3 / 300, i % 3);
            var first = (2 * y * 600 + 2 * x) * 3 + channel;
            var mean = (source[first] + source[first + 3] + source[first + 1800] + source[first + 1803]) / 4.0;
            Assert.InRange(scanned.Pixels.Span[i], mean - 0.51, mean + 0.51);
        }
    }

    [Fact]
    public async Task The_feeder_gives_its_three_sheets_then_nothing()
    {
        var scan = await Generic.StartAsync(new ScanRequest { Source = Feeder, Height = "1200" }.ToXml());
        var pages = new List<PixelImage>();
        for (var page = 1; page <= 3; page++)
        {
            pages.Add(PngReader.Read((await Generic.NextAsync(scan)).Data));
            ImageCompare.AssertSame(Pattern(page, 0, 0, 2550, 1200), pages[^1]);
        }
        Assert.NotEqual(0, ImageCompare.DifferentPixels(pages[0], pages[1]));
        Assert.Equal(HttpStatusCode.NotFound, (await Generic.NextAsync(scan)).Status);
    }

    [Fact]
    public async Task The_HP_answers_the_recorded_request()
    {
        var scan = await Hp.StartAsync(Fixture.Read("escl/ScanSettings.request.xml"));
        var (status, type, data) = await Hp.NextAsync(scan);
        Assert.Equal((HttpStatusCode.OK, "image/jpeg"), (status, type));
        var expected = PageScanner.Scan(1, new(0, 0, 2480, 3508), 75, inColor: false);
        Assert.Equal((620, 877), (expected.Width, expected.Height));
        Assert.InRange(ImageCompare.MeanDifference(expected, JpegReader.Read(data)), 0, 1.5);
        Assert.Equal(HttpStatusCode.NotFound, (await Hp.NextAsync(scan)).Status);
    }

    [Fact]
    public async Task A_colour_jpeg_is_close_to_the_pattern()
    {
        var request = new ScanRequest { X = "150", Y = "700", Width = "1203", Height = "853", Format = "image/jpeg" };
        var (_, _, data) = await Generic.NextAsync(await Generic.StartAsync(request.ToXml()));
        Assert.InRange(ImageCompare.MeanDifference(Pattern(1, 150, 700, 1203, 853), JpegReader.Read(data)), 0, 1.5);
    }

    [Fact]
    public async Task A_pdf_holds_the_page()
    {
        var request = new ScanRequest { Format = "application/pdf", Mode = "Grayscale8", Resolution = "75" };
        var (status, type, data) = await Generic.NextAsync(await Generic.StartAsync(request.ToXml()));
        Assert.Equal((HttpStatusCode.OK, "application/pdf"), (status, type));

        var text = Encoding.Latin1.GetString(data);
        Assert.StartsWith("%PDF-", text, StringComparison.Ordinal);
        Assert.Contains("/MediaBox [0 0 612.48 841.92]", text, StringComparison.Ordinal);
        for (var i = 1; i <= 5; i++) // the table of the file gives the position of each object
        {
            var line = text[(text.IndexOf("xref\n", StringComparison.Ordinal) + 5)..].Split('\n')[i + 1];
            Assert.StartsWith($"{i} 0 obj", text[int.Parse(line[..10], System.Globalization.CultureInfo.InvariantCulture)..], StringComparison.Ordinal);
        }
        var start = text.IndexOf("\u00FF\u00D8", StringComparison.Ordinal);
        var end = text.IndexOf("\nendstream", start, StringComparison.Ordinal);
        Assert.Equal((638, 877), (JpegReader.Read(data[start..end]).Width, JpegReader.Read(data[start..end]).Height));
    }

    [Fact]
    public async Task The_HP_at_rest_answers_as_recorded()
    {
        Assert.Equal(Fixture.Read("escl/ScannerCapabilities.xml"), await Http.GetByteArrayAsync(new Uri(Simulator.Hp.Address, "eSCL/ScannerCapabilities"), Cancel));
        Assert.Equal(Fixture.Read("escl/ScannerStatus.xml"), await Http.GetByteArrayAsync(new Uri(Simulator.Hp.Address, "eSCL/ScannerStatus"), Cancel));
    }

    [Fact]
    public async Task The_two_scanners_differ_where_the_standard_leaves_a_choice()
    {
        var settings = new ScanRequest { Format = "image/jpeg", Resolution = "75" }.ToXml();
        using var absolute = await Hp.PostAsync(settings);
        Assert.StartsWith(Simulator.Hp.Address.ToString(), absolute.Headers.Location!.OriginalString, StringComparison.Ordinal);
        using var ready = await Http.GetAsync(new Uri($"{absolute.Headers.Location}/NextDocument"), Cancel);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode); // it waited

        using var relative = await Generic.PostAsync(settings);
        Assert.StartsWith("/eSCL/ScanJobs/", relative.Headers.Location!.OriginalString, StringComparison.Ordinal);
        using var tooEarly = await Http.GetAsync(new Uri(Simulator.Scanner.Address, $"{relative.Headers.Location}/NextDocument"), Cancel);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, tooEarly.StatusCode);
        Assert.NotNull(tooEarly.Headers.RetryAfter);
    }

    [Fact]
    public async Task A_scan_can_be_cancelled_and_blocks_another_one()
    {
        var scan = await Generic.StartAsync(new ScanRequest().ToXml());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Generic.PostAsync(new ScanRequest().ToXml())).StatusCode);
        Assert.Equal("Processing", (await Generic.StatusAsync()).State);
        Assert.Equal(HttpStatusCode.OK, (await Http.DeleteAsync(scan, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Http.DeleteAsync(scan, Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.Gone, (await Generic.NextAsync(scan)).Status);
        Assert.Equal(("Idle", "ScannerAdfLoaded", "Canceled"), await Generic.StatusAsync());
    }

    [Fact]
    public async Task Cancelling_frees_a_client_that_waits()
    {
        using var simulator = new Simulator(SimulatorPorts.Free, Fast with { ScannedPage = TimeSpan.FromMinutes(5) });
        await simulator.StartAsync();
        var client = new ScanClient(Http, simulator.Hp.Address);
        var scan = await client.StartAsync(new ScanRequest { Format = "image/jpeg" }.ToXml());
        var waiting = client.NextAsync(scan);
        await Task.Delay(50, Cancel);
        Assert.False(waiting.IsCompleted);
        await Http.DeleteAsync(scan, Cancel);
        Assert.Equal(HttpStatusCode.Gone, (await waiting).Status);
    }

    [Fact]
    public async Task A_forgotten_scan_is_abandoned()
    {
        using var simulator = new Simulator(SimulatorPorts.Free, Fast with { ForgottenScan = TimeSpan.FromMilliseconds(50) });
        await simulator.StartAsync();
        var client = new ScanClient(Http, simulator.Scanner.Address);
        await client.StartAsync(new ScanRequest().ToXml());
        await Task.Delay(100, Cancel);
        Assert.Equal(("Idle", "ScannerAdfLoaded", "Aborted"), await client.StatusAsync());
    }

    [Fact]
    public async Task Impossible_requests_are_refused()
    {
        foreach (var text in new[] { "<not xml", "<!DOCTYPE a [<!ENTITY b \"c\">]><ScanSettings/>", "<Other/>" })
            Assert.Equal(HttpStatusCode.BadRequest, (await Generic.PostAsync(Encoding.UTF8.GetBytes(text))).StatusCode);

        ScanRequest usual = new();
        ScanRequest[] impossible =
        [
            usual with { Resolution = "123" }, usual with { Width = "9999" }, usual with { X = "2000" }, usual with { Mode = "BlackAndWhite1" },
            usual with { Format = "image/tiff" }, usual with { Source = "Camera" }, usual with { Width = "abc" },
        ];
        foreach (var request in impossible) Assert.Equal(HttpStatusCode.Conflict, (await Generic.PostAsync(request.ToXml())).StatusCode);

        var emptyFeeder = usual with { Source = Feeder, Format = "image/jpeg" };
        Assert.Equal(HttpStatusCode.Conflict, (await Hp.PostAsync(emptyFeeder.ToXml())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Http.GetAsync(new Uri(Simulator.Scanner.Address, "eSCL/ScanJobs/unknown/NextDocument"), Cancel)).StatusCode);
    }
}
