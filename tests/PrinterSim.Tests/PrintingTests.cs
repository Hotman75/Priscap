using System.IO.Compression;
using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Documents;
using PrinterApp.PrinterSim.Imaging;
using PrinterApp.Tests;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>What is received is what was sent, to the pixel.</summary>
public sealed class PrintingTests : SimulatorTest
{
    private ReceivedDocument Received(string device, int job) =>
        Simulator.Devices.Single(d => d.Name == device).Printed!.Documents.Single(d => d.JobId == job);

    [Theory]
    [InlineData("printer")]
    [InlineData("hp")]
    public async Task Pages_arrive_identical_whatever_the_way_they_are_sent(string device)
    {
        PixelImage first = TestPages.Difficult(1), second = TestPages.Difficult(2);
        var client = Client(device);

        var direct = await client.PrintAsync(PwgEncoder.Encode(first));
        var compressed = await client.PrintAsync(Gzip(PwgEncoder.Encode(first, second)), IppTestClient.Pwg.With("compression", IppValue.Keyword("gzip")));
        var created = await client.SendAsync(IppOperation.CreateJob);
        Assert.Equal(IppAnswers.Pending, created.Group(IppTag.JobAttributes)["job-state"][0].AsInteger());
        var separate = created.JobId();
        var sent = await client.SendAsync(IppOperation.SendDocument,
            IppTestClient.JobId(separate).With("document-format", IppTestClient.Pwg["document-format"][0]).With("last-document", IppValue.Boolean(true)),
            document: PwgEncoder.Encode(first));
        Assert.Equal(IppStatus.Ok, sent.Status());

        await client.WaitAsync(separate, IppAnswers.Completed);
        var end = await client.WaitAsync(compressed, IppAnswers.Completed);
        Assert.Equal(["2"], end.Texts("job-impressions-completed"));
        ImageCompare.AssertSame(first, Assert.Single(Received(device, direct).ReadPages()));
        ImageCompare.AssertSame(first, Assert.Single(Received(device, separate).ReadPages()));
        var pages = Received(device, compressed).ReadPages();
        Assert.Equal(2, pages.Count);
        ImageCompare.AssertSame(first, pages[0]);
        ImageCompare.AssertSame(second, pages[1]);
    }

    [Fact]
    public async Task A_colour_page_arrives_identical()
    {
        var page = TestPages.Difficult(6, channels: 3);
        var job = await Client("hp").PrintAsync(PwgEncoder.Encode(page));
        await Client("hp").WaitAsync(job, IppAnswers.Completed);
        ImageCompare.AssertSame(page, Assert.Single(Received("hp", job).ReadPages()));
    }

    [Fact]
    public async Task One_changed_pixel_is_seen()
    {
        var page = TestPages.Difficult(3);
        var pixels = page.Pixels.ToArray();
        pixels[100 * page.Width + 500]++;
        var job = await Client("printer").PrintAsync(PwgEncoder.Encode(page with { Pixels = pixels }));
        await Client("printer").WaitAsync(job, IppAnswers.Completed);
        var received = Assert.Single(Received("printer", job).ReadPages());
        Assert.Equal(1, ImageCompare.DifferentPixels(page, new(received.Width, received.Height, 1, received.Pixels)));
    }

    [Fact]
    public async Task A_damaged_document_is_aborted()
    {
        var page = PwgEncoder.Encode(TestPages.Difficult(4));
        byte[][] damaged = [page[..^50], [.. "RaS2"u8], [.. "anything"u8], [.. page, 0], [.. page[..4], .. new byte[1796]]];
        foreach (var document in damaged)
        {
            var job = await Client("printer").PrintAsync(document);
            var end = await Client("printer").WaitAsync(job, IppAnswers.Aborted);
            Assert.Contains("document-format-error", end.Texts("job-state-reasons"));
        }
        Assert.Empty(Simulator.Printer.Printed!.Documents);
    }

    [Fact]
    public async Task A_jpeg_is_accepted_and_a_truncated_one_is_aborted()
    {
        var jpeg = await new ScanClient(Http, Simulator.Hp.Address).ScanJpegAsync();
        var client = Client("printer");
        var whole = await client.PrintAsync(jpeg, IppTestClient.Format("image/jpeg"));
        await client.WaitAsync(whole, IppAnswers.Completed);
        Assert.Equal(jpeg, Received("printer", whole).Data.ToArray());
        var truncated = await client.PrintAsync(jpeg[..^100], IppTestClient.Format("image/jpeg"));
        await client.WaitAsync(truncated, IppAnswers.Aborted);
    }

    [Fact]
    public async Task The_job_keeps_its_attributes()
    {
        var job = await Client("printer").PrintAsync(TestPages.Small,
            job: IppTestClient.Keywords("sides", "two-sided-long-edge").With("copies", IppValue.Integer(2)));
        var end = await Client("printer").WaitAsync(job, IppAnswers.Completed);
        Assert.Equal(["2"], end.Texts("job-impressions-completed"));
        Assert.Equal(["1"], end.Texts("job-media-sheets-completed"));
        var kept = Received("printer", job).Attributes;
        Assert.Equal(["sides", "copies"], kept.Names());
        Assert.Equal(["two-sided-long-edge"], kept.Texts("sides"));
    }

    [Fact]
    public async Task Received_documents_can_be_written_to_a_folder()
    {
        using var folder = new TemporaryFolder();
        using var simulator = new Simulator(SimulatorPorts.Free, Fast, folder.Root);
        await simulator.StartAsync();
        var client = new IppTestClient(Http, simulator.Printer.Address);
        var page = TestPages.Difficult(7);
        await client.WaitAsync(await client.PrintAsync(PwgEncoder.Encode(page)), IppAnswers.Completed);

        ImageCompare.AssertSame(page, PngReader.Read(await File.ReadAllBytesAsync(folder["printer/job-0001-p1.png"], Cancel)));
        Assert.True(File.Exists(folder["printer/job-0001.pwg"]));
        Assert.True(File.Exists(folder["printer/job-0001.json"]));
    }

    private static byte[] Gzip(byte[] data)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest)) gzip.Write(data);
        return output.ToArray();
    }
}
