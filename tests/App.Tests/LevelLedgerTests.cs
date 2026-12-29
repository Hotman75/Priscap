using PrinterApp.App.Ink;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Identity;
using PrinterApp.Devices.Registry;
using PrinterApp.Devices.Usage;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

/// <summary>The levels of a printer of any brand, through time.</summary>
public sealed class LevelLedgerTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly SetClock _clock = new();
    private readonly RegisteredPrinter _printer = new(Guid.NewGuid(), "", new DeviceIdentity(null, null, null, null), default);

    [Fact]
    public async Task Cleanings_are_estimated_across_restarts_from_levels_and_pages()
    {
        await NoteAsync(Open(), pages: 10, percent: 90);
        _clock.Now += TimeSpan.FromDays(1);
        for (var week = 0; week <= 6; week++, _clock.Now += TimeSpan.FromDays(7))
            await NoteAsync(Open(), pages: 10, percent: 90 - (week * 5));
        Assert.Equal(100, Assert.Single(Open().EstimateOf(_printer.Id).Cartridges).UpkeepPercent);

        Open().KeepOnly([_printer.Id]);
        Assert.NotEmpty(Open().EstimateOf(_printer.Id).Cartridges);
        Open().KeepOnly([]);
        Assert.Equal(30, Open().EstimateOf(_printer.Id).DaysLeft);
    }

    [Fact]
    public async Task Levels_read_while_a_page_came_out_or_while_the_printer_worked_are_not_kept()
    {
        var ledger = Open();
        await NoteAsync(ledger, 10, 90, pagesAfter: 11);
        await NoteAsync(ledger, 10, null);
        await NoteAsync(ledger, 10, 90, isAtRest: false);
        Assert.False(File.Exists(_folder["level-ledger.json"]));
    }

    [Fact]
    public async Task A_print_that_starts_does_not_lose_what_was_kept_but_a_removal_does()
    {
        var ledger = Open();
        await NoteAsync(ledger, 10, 90);
        _clock.Now += TimeSpan.FromDays(12);
        await NoteAsync(ledger, 10, 90);
        await NoteAsync(ledger, 10, 80, isAtRest: false);
        Assert.Equal(18, ledger.EstimateOf(_printer.Id).DaysLeft);

        var isKnown = true;
        var observer = new InkLevelObserver(ledger, _clock, (_, _) => Task.FromResult<IReadOnlyList<PrinterSupply>?>([Ink(80)]), (_, _) => Task.FromResult<PageCount?>(Pages(10)));
        // Removed between the check and the writing.
        _clock.Now += TimeSpan.FromDays(1);
        await observer.NoteAsync(_printer, Pages(10), _clock.Now, () => true, () => isKnown && !(isKnown = false), TestContext.Current.CancellationToken);
        Assert.Equal(30, ledger.EstimateOf(_printer.Id).DaysLeft);
    }

    [Fact]
    public async Task A_clock_that_was_ahead_does_not_stop_what_follows()
    {
        var ledger = Open();
        await NoteAsync(ledger, 10, 90);
        var now = _clock.Now;
        _clock.Now = now.AddYears(4);
        await NoteAsync(ledger, 10, 80);
        _clock.Now = now.AddDays(12);
        await NoteAsync(ledger, 10, 80);
        Assert.Equal(18, ledger.EstimateOf(_printer.Id).DaysLeft);
    }

    [Fact]
    public void A_damaged_file_leaves_what_is_whole()
    {
        File.WriteAllText(_folder["level-ledger.json"], $$"""
            {"version":1,"data":{"{{_printer.Id}}":[null,{"pages":3},{"pages":3,"levels":[null]}],"{{Guid.NewGuid()}}": null } }
            """);
        Assert.Equal(30, Open().EstimateOf(_printer.Id).DaysLeft);
    }

    [Fact]
    public void Only_ink_and_toner_that_are_measured_count_and_twin_cartridges_stay_apart()
    {
        PrinterSupply[] supplies =
        [
            Ink(70), Ink(null), Ink(60), Ink(50) with { Kind = PrinterSupplyKind.Waste }, Ink(50) with { Kind = PrinterSupplyKind.Toner }, Ink(50) with { Colors = [] },
            Ink(40) with { Colors = ["#00FFFF", "#FF00FF"] },
        ];
        var levels = CartridgeLevel.Of(supplies);
        Assert.Equal([new("#000000", 0, 70), new("#000000", 2, 60), new("#000000", 0, 50, PrinterSupplyKind.Toner), new("#00FFFF#FF00FF", 0, 40)], levels);
        Assert.Equal(["#00FFFF", "#FF00FF"], levels[3].ColorList);
        Assert.Equal(4, levels.Select(l => l.Key).Distinct().Count());
    }

    public void Dispose() => _folder.Dispose();

    private LevelLedger Open() => new(new DataFolder(_folder.Root), _ => { });

    private Task NoteAsync(LevelLedger ledger, long pages, int? percent, long? pagesAfter = null, bool isAtRest = true) =>
        new InkLevelObserver(ledger, _clock,
                (_, _) => Task.FromResult<IReadOnlyList<PrinterSupply>?>(percent is null ? null : [Ink(percent)]),
                (_, _) => Task.FromResult<PageCount?>(Pages(pagesAfter ?? pages)))
            .NoteAsync(_printer, Pages(pages), _clock.Now, () => isAtRest, () => true, TestContext.Current.CancellationToken);

    private static PageCount Pages(long number) => new(number, PageCounter.Standard);

    private static PrinterSupply Ink(int? percent) => new("", PrinterSupplyKind.Ink, ["#000000"], percent, PrinterSupplyState.Good);
}
