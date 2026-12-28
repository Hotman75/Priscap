namespace PrinterApp.Scanning.Tests;

public class SimulatedScanTests : ScanningTest
{
    [Theory]
    [InlineData(Hp)]
    [InlineData(Generic)]
    public async Task Scans_the_glass(string device)
    {
        using var scanner = Scanner(device);

        var (pages, error) = await ScanAsync(scanner, await TicketAsync(device, new() { Resolution = 75, Color = ScanColor.Gray }));

        Assert.Null(error);
        var page = Assert.Single(pages);
        Assert.Equal((1, ScanFormat.Jpeg), (page.Number, page.Format));
        // The scanner is free again at once.
        Assert.Null((await ScanAsync(scanner, await TicketAsync(device, new() { Resolution = 75 }))).Error);
    }

    [Fact]
    public async Task Scans_every_sheet_of_the_feeder()
    {
        using var scanner = Scanner(Generic);

        var (pages, error) = await ScanAsync(scanner, await TicketAsync(Generic, new() { Source = ScanSource.Feeder, Resolution = 75 }));

        Assert.Null(error);
        Assert.Equal([1, 2, 3], pages.Select(p => p.Number));
        Assert.Equal(3, pages.Select(p => Convert.ToHexString(p.Data.Span)).Distinct().Count());
    }

    [Fact]
    public async Task Says_that_the_feeder_is_empty()
    {
        using var scanner = Scanner(Hp);

        var (pages, error) = await ScanAsync(scanner, await TicketAsync(Hp, new() { Source = ScanSource.Feeder }));

        Assert.Empty(pages);
        Assert.Equal((ScanError.FeederEmpty, "ScannerAdfEmpty"), (error?.Error, error?.Code));
    }

    [Theory]
    [InlineData("busy", ScanError.Busy)]
    [InlineData("jam", ScanError.FeederJam)]
    [InlineData("offline", ScanError.Unreachable)]
    public async Task Says_why_it_cannot_start(string scenario, ScanError expected)
    {
        var ticket = await TicketAsync(Generic, new() { Source = ScanSource.Feeder });
        await ChangeAsync(Generic, scenario);
        using var scanner = Scanner(Generic);

        Assert.Equal(expected, (await ScanAsync(scanner, ticket)).Error?.Error);
    }

    [Theory]
    [InlineData("jam", ScanError.FeederJam)]
    [InlineData("offline", ScanError.ContactLost)]
    public async Task Keeps_the_pages_received_before_a_problem(string scenario, ScanError expected)
    {
        using var scanner = Scanner(Generic);
        List<ScannedPage> pages = [];

        var error = await Assert.ThrowsAsync<ScanException>(async () =>
        {
            await foreach (var page in scanner.ScanAsync(await TicketAsync(Generic, new() { Source = ScanSource.Feeder, Resolution = 75 }), Cancel))
            {
                pages.Add(page);
                await ChangeAsync(Generic, scenario);
            }
        });

        Assert.Equal(expected, error.Error);
        Assert.Single(pages);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Frees_the_scanner_when_the_user_stops(bool byLeaving)
    {
        using var scanner = Scanner(Generic);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var ticket = await TicketAsync(Generic, new() { Source = ScanSource.Feeder, Resolution = 75 });

        async Task ScanOnePageAsync()
        {
            await foreach (var _ in scanner.ScanAsync(ticket, stop.Token))
            {
                if (byLeaving) break;
                await stop.CancelAsync();
            }
        }
        if (byLeaving) await ScanOnePageAsync();
        else await Assert.ThrowsAnyAsync<OperationCanceledException>(ScanOnePageAsync);

        Assert.Equal(3, (await ScanAsync(scanner, ticket)).Pages.Count);
    }

    [Fact]
    public async Task Reads_the_state()
    {
        using var scanner = Scanner(Generic);

        Assert.Equal((ScannerState.Idle, FeederState.Loaded), Short(await scanner.ReadStateAsync(Cancel)));
        await ChangeAsync(Generic, "jam");
        Assert.Equal(FeederState.Jammed, (await scanner.ReadStateAsync(Cancel))?.Feeder);
        await ChangeAsync(Generic, "offline");
        Assert.Null(await scanner.ReadStateAsync(Cancel));

        static (ScannerState?, FeederState?) Short(ScannerReading? reading) => (reading?.State, reading?.Feeder);
    }
}
