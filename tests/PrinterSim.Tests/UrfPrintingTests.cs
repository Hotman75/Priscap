namespace PrinterApp.PrinterSim.Tests;

/// <summary>Apple Raster through a print job, to the printer that accepts it.</summary>
public sealed class UrfPrintingTests : SimulatorTest
{
    /// <summary>Two pages of one gray pixel.</summary>
    private static byte[] TwoPages => [.. "UNIRAST\0"u8, 0, 0, 0, 2, .. Page(10), .. Page(20)];

    private static byte[] Page(byte pixel) =>
        [8, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 1, 0x2C, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, pixel];

    [Fact]
    public async Task Its_pages_are_counted_and_kept()
    {
        var client = Client("hp");
        var id = await client.PrintAsync(TwoPages, IppTestClient.Format("image/urf"));
        var job = await client.WaitAsync(id, IppAnswers.Completed);
        Assert.Equal(["2"], job.Texts("job-impressions-completed"));
        var document = Assert.Single(Simulator.Hp.Printed!.Documents);
        Assert.Equal([10, 20], document.ReadPages().Select(p => p.Pixels.Span[0]));
    }

    [Fact]
    public async Task A_damaged_file_aborts_the_job()
    {
        var client = Client("hp");
        var answer = await client.PrintAsync(TwoPages[..^1], IppTestClient.Format("image/urf"));
        await client.WaitAsync(answer, IppAnswers.Aborted);
    }
}
