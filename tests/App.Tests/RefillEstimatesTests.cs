using PrinterApp.App.Ink;
using PrinterApp.App.Refills;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Usage;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class RefillEstimatesTests : IDisposable
{
    private const string Black = "#000000", Cyan = "#00FFFF";
    private const string BlackKey = $"Ink{Black}:0";

    private readonly TemporaryFolder _folder = new();
    private readonly Guid _printer = Guid.NewGuid();
    private readonly PrinterSupply[] _supplies = [Ink(Cyan), Ink(Black)];

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void What_is_left_is_what_the_cartridges_before_printed_less_the_pages_since()
    {
        Follow();
        Estimates().Note(_printer, BlackKey, _supplies, Count(1100));

        // Found again after a restart.
        var black = BlackOf(Count(1160));
        Assert.Equal(200, black.FullPages);
        Assert.Equal((60L, 140L, false), (black.Estimate!.PagesSince!.Value, black.Estimate.PagesLeft!.Value, black.Estimate.IsEnding));
    }

    [Fact]
    public void Keys_follow_the_order_of_the_printer()
    {
        PrinterSupply[] supplies = [Ink(Black), Ink(Cyan), Ink(Black)];
        Assert.Equal([BlackKey, $"Ink{Cyan}:0", $"Ink{Black}:1"], Estimates().Read(_printer, supplies, Count(1)).Cartridges.Select(c => c.Key));
    }

    [Theory]
    [InlineData(1269, PrinterSupplyState.Unknown, false)]
    [InlineData(1270, PrinterSupplyState.Unknown, true)]
    [InlineData(1270, PrinterSupplyState.Empty, true)]
    [InlineData(5000, PrinterSupplyState.Unknown, true)]
    public void The_end_is_told_before_it_comes(long pages, PrinterSupplyState state, bool isEnding)
    {
        Follow();
        Estimates().Note(_printer, BlackKey, _supplies, Count(1100));
        var estimate = Estimates().Read(_printer, [Ink(Black) with { State = state }], Count(pages)).Cartridges[0].Estimate!;
        Assert.Equal(isEnding, estimate.IsEnding);
        Assert.True(estimate.PagesLeft >= 0);
    }

    [Fact]
    public void A_level_that_is_good_again_is_that_of_a_new_cartridge()
    {
        Follow();
        PrinterSupply[] good = [Ink(Cyan), Ink(Black) with { State = PrinterSupplyState.Good }];
        Estimates().Note(_printer, BlackKey, _supplies, Count(1100));
        Assert.All(Estimates().Read(_printer, good, Count(1290)).Cartridges, c => Assert.Null(c.Estimate));
        // For good: a low level later is not that of the refill.
        Assert.Null(BlackOf(Count(1290)).Estimate);
    }

    [Fact]
    public void A_refill_that_the_printer_takes_for_a_good_cartridge_is_still_counted()
    {
        Follow();
        PrinterSupply[] good = [Ink(Cyan), Ink(Black) with { State = PrinterSupplyState.Good }];
        Estimates().Note(_printer, BlackKey, good, Count(1100));
        var estimate = Estimates().Read(_printer, good, Count(1290)).Cartridges.Single(c => c.Key == BlackKey).Estimate!;
        Assert.Equal((10L, false), (estimate.PagesLeft!.Value, estimate.IsEnding));
    }

    [Fact]
    public void Without_a_cartridge_to_compare_with_the_pages_are_counted_and_nothing_is_guessed()
    {
        Estimates().Note(_printer, BlackKey, _supplies, Count(1100));
        var black = BlackOf(Count(1160));
        Assert.Null(black.FullPages);
        Assert.Equal((60L, null, false), (black.Estimate!.PagesSince!.Value, black.Estimate.PagesLeft, black.Estimate.IsEnding));
    }

    [Fact]
    public void A_counter_that_started_again_is_not_subtracted()
    {
        Follow();
        Estimates().Note(_printer, BlackKey, _supplies, Count(1100));
        foreach (var now in new[] { Count(3), new PageCount(1160, PageCounter.Impressions), null })
        {
            var estimate = BlackOf(now).Estimate!;
            Assert.Equal((null, null, false), (estimate.PagesSince, estimate.PagesLeft, estimate.IsEnding));
        }
    }

    [Fact]
    public void A_counter_of_an_unknown_unit_or_another_cartridge_is_refused()
    {
        var unsure = new PageCount(10, PageCounter.Standard);
        Assert.False(Estimates().Read(_printer, _supplies, unsure).CanCount);
        Assert.Throws<BridgeException>(() => Estimates().Note(_printer, BlackKey, _supplies, unsure));
        Assert.Throws<BridgeException>(() => Estimates().Note(_printer, BlackKey, _supplies, null));
        Assert.Throws<BridgeException>(() => Estimates().Note(_printer, "Ink#123456:0", _supplies, Count(10)));
        Assert.False(Estimates().HasAny(_printer));
    }

    [Fact]
    public void Stopping_or_removing_the_printer_forgets()
    {
        Estimates().Note(_printer, BlackKey, _supplies, Count(10));
        Estimates().Stop(_printer, BlackKey);
        Estimates().Stop(_printer, BlackKey);
        Assert.False(Estimates().HasAny(_printer));

        Estimates().Note(_printer, BlackKey, _supplies, Count(10));
        Store().KeepOnly([_printer]);
        Assert.True(Estimates().HasAny(_printer));
        Store().KeepOnly([]);
        Assert.False(Estimates().HasAny(_printer));
    }

    [Fact]
    public void What_a_damaged_file_holds_is_left_out()
    {
        File.WriteAllText(_folder["refilled-cartridges.json"], $$"""
            {"version":1,"data":{"{{_printer}}":{"{{BlackKey}}":null,"a":{"at":"2027-01-02T00:00:00Z","pages":-1,"counter":"hp","fullPages":null},"b":{"at":"2027-01-02T00:00:00Z","pages":1,"counter":"hp","fullPages":0} } } }
            """);
        Assert.False(Estimates().HasAny(_printer));
        Estimates().Note(_printer, BlackKey, _supplies, Count(10));
        Assert.True(Estimates().HasAny(_printer));
    }

    private RefillableCartridge BlackOf(PageCount? now) => Estimates().Read(_printer, _supplies, now).Cartridges.Single(c => c.Key == BlackKey);

    /// <summary>A black cartridge that went from 80 to 30 in 100 pages: 200 for a full one.</summary>
    private void Follow()
    {
        var levels = Levels();
        var day = new DateTimeOffset(2027, 1, 2, 0, 0, 0, TimeSpan.Zero);
        for (var i = 0; i <= 6; i++)
            levels.Note(_printer, new(day.AddDays(i), day.AddDays(i), 980 + (20 * i), PageCounter.Hp, [new(Black, 0, 90 - (10 * i))]));
    }

    private LevelLedger Levels() => new(new DataFolder(_folder.Root), ex => throw ex);

    private RefillStore Store() => new(new DataFolder(_folder.Root), _ => { });

    private RefillEstimates Estimates() => new(Store(), Levels(), TimeProvider.System);

    private static PageCount Count(long pages) => new(pages, PageCounter.Hp);

    private static PrinterSupply Ink(string color) => new("Cartridge", PrinterSupplyKind.Ink, [color], null, PrinterSupplyState.Unknown);
}
