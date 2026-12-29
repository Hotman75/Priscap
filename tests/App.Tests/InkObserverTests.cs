using PrinterApp.App.Ink;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Devices.Identity;
using PrinterApp.Devices.Registry;
using PrinterApp.Devices.Usage;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class InkObserverTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly SetClock _clock = new();

    [Fact]
    public async Task The_pages_counted_after_a_print_are_told_but_not_those_counted_during_it()
    {
        var told = new List<long>();
        var printer = new RegisteredPrinter(Guid.NewGuid(), "", new DeviceIdentity(null, null, null, null), _clock.Now);
        var ledger = new InkLedger(new DataFolder(_folder.Root), _ => { });
        var observer = new InkObserver(ledger, _clock, (_, _) => Task.FromResult<RegisteredPrinter?>(null), _ => true, (_, pages) => told.Add(pages.Number));

        await observer.BeginAsync(printer.Id);
        _clock.Now += TimeSpan.FromSeconds(10);
        await observer.NoteAsync(printer, Counted(10), _clock.Now, TestContext.Current.CancellationToken);
        Assert.Empty(told);

        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();
        await Task.WhenAny(observer.EndAsync(printer.Id, PrintEnding.Regular, 1, stop.Token));
        _clock.Now += TimeSpan.FromSeconds(10);
        await observer.NoteAsync(printer, Counted(11), _clock.Now, TestContext.Current.CancellationToken);
        Assert.Equal([11], told);
    }

    public void Dispose() => _folder.Dispose();

    private static PrinterUsage Counted(long pages) => new(new(pages, PageCounter.Hp), []) { Drops = [new CartridgeDrops(["#000000"], 100, 10, null, null)] };
}
