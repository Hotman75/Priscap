using PrinterApp.App.Ink;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Usage;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class PageCostTests : IDisposable
{
    private const string Black = "Ink#000000:0";

    private static readonly DateTimeOffset Start = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly TemporaryFolder _folder = new();
    private readonly Guid _printer = Guid.NewGuid();

    [Fact]
    public void A_cartridge_is_measured_from_one_fall_of_its_level_to_another()
    {
        // Steps of ten points every forty pages, seen from the middle of a step to the middle of another.
        Assert.Equal(400, YieldOf([(0, 90), (20, 80), (60, 70), (100, 60), (130, 60)]));
        // What cleanings took counts: ten more points without a page.
        Assert.Equal(300, YieldOf([(0, 90), (20, 80), (60, 70), (100, 60), (100, 50), (140, 40)]));
        // Two digits, no more.
        Assert.Equal(1200, YieldOf([(0, 100), (10, 99), (100, 92), (190, 84), (280, 77), (370, 70)]));
    }

    [Fact]
    public void Nothing_is_told_from_too_little()
    {
        Assert.Null(YieldOf([]));
        Assert.Null(YieldOf([(0, 90)]));
        // One fall does not say when the ink before it was used.
        Assert.Null(YieldOf([(0, 90), (500, 40)]));
        Assert.Null(YieldOf([(0, 90), (20, 80), (100, 62)]));
        Assert.Null(YieldOf([(0, 90), (1, 80), (19, 40)]));
    }

    [Fact]
    public void Nothing_is_counted_across_a_new_cartridge_nor_another_counter()
    {
        // 30 points in 60 pages, then 20 points in 40 pages.
        Assert.Equal(200, YieldOf([(0, 50), (10, 40), (70, 10), (900, 100), (910, 90), (950, 70)]));
        // The counter went back to zero.
        Assert.Equal(200, YieldOf([(5000, 90), (5010, 80), (5070, 50), (3, 50), (13, 40), (53, 20)]));
        // It changed for another one.
        List<LevelReading> readings = [At(0, 100, 90), At(1, 110, 80), At(2, 170, 50)];
        readings.AddRange(new[] { At(3, 9000, 50), At(4, 9010, 40), At(5, 9050, 20) }.Select(r => r with { Counter = PageCounter.Hp }));
        Assert.Equal(200, CartridgeYield.Of(readings)[Black]);
    }

    [Fact]
    public void A_cartridge_replaced_while_the_app_was_closed_is_not_taken_for_a_long_one()
    {
        // What was left could not print a thousand pages.
        Assert.Equal(400, YieldOf([(0, 100), (20, 90), (100, 70), (1100, 65)]));
        // Nothing tells yet how fast the level falls.
        Assert.Null(YieldOf([(0, 100), (20, 95), (1100, 65)]));
        // Many pages, but fewer than what was left could print.
        Assert.Equal(400, YieldOf([(0, 100), (20, 95), (100, 75), (300, 25)]));
        // Toner lasts longer: hundreds of pages may pass unseen.
        LevelReading Toner(int day, long pages, int percent) => At(day, pages, 0) with { Levels = [new("#000000", 0, percent, PrinterSupplyKind.Toner)] };
        Assert.Equal(2000, CartridgeYield.Of([Toner(0, 0, 100), Toner(1, 20, 99), Toner(2, 420, 79)])["Toner#000000:0"]);
    }

    [Fact]
    public void The_cartridge_in_place_counts_rather_than_a_smaller_one_before_it()
    {
        (long, int)[] small = [(0, 100), (10, 95), (110, 45)];
        Assert.Equal(200, YieldOf(small));
        Assert.Equal(200, YieldOf([.. small, (110, 100), (120, 98), (180, 88)]));
        Assert.Equal(600, YieldOf([.. small, (110, 100), (120, 98), (210, 83), (300, 68)]));
    }

    [Fact]
    public void Counters_that_may_not_be_pages_give_no_measure()
    {
        LevelReading[] readings = [At(0, 0, 90), At(1, 20, 80), At(2, 100, 60)];
        Assert.NotEmpty(CartridgeYield.Of(readings));
        Assert.Empty(CartridgeYield.Of([.. readings.Select(r => r with { Counter = PageCounter.Standard })]));

        PrinterSupply[] supplies = [new("", PrinterSupplyKind.Ink, ["#000000"], 70, PrinterSupplyState.Good)];
        var ledger = Ledger();
        var costing = new PageCosting(ledger, Prices());
        Assert.True(costing.Of(_printer, supplies).CountsPages);
        Assert.False(costing.Of(_printer, supplies, isCounterMissing: true).CountsPages);
        // A counter known before is believed over one silence.
        ledger.Note(_printer, readings[0]);
        Assert.True(costing.Of(_printer, supplies, isCounterMissing: true).CountsPages);
        ledger.Note(_printer, At(3, 200, 50) with { Counter = PageCounter.Standard });
        Assert.False(costing.Of(_printer, supplies).CountsPages);
    }

    [Fact]
    public void A_price_stays_shown_for_a_printer_that_is_off_and_never_counted_its_pages()
    {
        PrinterSupply[] supplies = [new("", PrinterSupplyKind.Toner, ["#00FFFF", "#FF00FF"], 70, PrinterSupplyState.Good)];
        var costing = new PageCosting(Ledger(), Prices());
        costing.SetPrice(_printer, supplies, "Toner#00FFFF#FF00FF:0", 20);
        var cost = Assert.Single(costing.Of(_printer, []).Cartridges);
        Assert.Equal((PrinterSupplyKind.Toner, 20), (cost.Kind, cost.Price?.Amount));
        Assert.Equal(["#00FFFF", "#FF00FF"], cost.Colors);
        costing.SetPrice(_printer, [], cost.Cartridge, null);
        Assert.Empty(costing.Of(_printer, []).Cartridges);
        Assert.All(["", "Ink", "#000000:0", "Ink#000000", "Nothing#000000:0", "Ink#000000:x"], key => Assert.Null(CartridgeLevel.OfKey(key)));
    }

    [Fact]
    public void What_is_learned_is_told_once()
    {
        var ledger = Ledger();
        var told = 0;
        ledger.Changed += _ => told++;
        ledger.Note(_printer, At(0, 0, 90));
        ledger.Note(_printer, At(1, 0, 90));
        ledger.Note(_printer, At(2, 5, 90));
        Assert.Equal(2, told);
    }

    [Fact]
    public void A_file_from_before_toner_was_kept_is_read_as_ink()
    {
        File.WriteAllText(Path.Combine(_folder.Root, "level-ledger.json"), $$"""
            { "version": 1, "data": { "{{_printer}}": [{ "since": "2026-06-01T00:00:00+00:00", "until": "2026-06-01T00:00:00+00:00", "pages": 3, "counter": "standard", "levels": [{ "colors": "#000000", "place": 0, "percent": 70 }] }] } }
            """);
        Assert.Equal(new("#000000", 0, 70, PrinterSupplyKind.Ink), Assert.Single(Ledger().CartridgesOf(_printer)));
    }

    [Fact]
    public void A_cartridge_taken_out_or_a_level_that_hesitates_changes_nothing()
    {
        Assert.Equal(200, YieldOf([(0, 90), (10, 80), (70, 50), (70, 0), (70, 50), (75, 48), (95, 38)]));
        Assert.Equal(200, YieldOf([(0, 90), (10, 80), (30, 71), (31, 73), (70, 50)]));
        // Replaced by a full one after a single long fall: its pages are not given to the next.
        Assert.Equal(200, YieldOf([(0, 100), (10, 99), (900, 40), (900, 100), (910, 90), (970, 60)]));
    }

    [Fact]
    public void Each_cartridge_has_its_own_measure_even_when_it_was_not_always_read()
    {
        CartridgeLevel ink = new("#000000", 0, 0), toner = ink with { Kind = PrinterSupplyKind.Toner };
        LevelReading Both(int day, long pages, int? first, int? second) => At(day, pages, 0) with
        {
            Levels = [.. new[] { (ink, first), (toner, second) }.Where(l => l.Item2 is not null).Select(l => l.Item1 with { Percent = l.Item2!.Value })],
        };
        var yields = CartridgeYield.Of([Both(0, 0, 90, 90), Both(1, 10, 80, null), Both(2, 20, 70, 80), Both(3, 70, 50, 70), Both(4, 120, null, 60)]);
        Assert.Equal(200, yields[Black]);
        Assert.Equal(500, yields["Toner#000000:0"]);
    }

    [Fact]
    public void Toner_does_not_count_among_the_cleanings_of_ink()
    {
        var ledger = Ledger();
        ledger.Note(_printer, At(0, 1, 90) with { Levels = [new("#000000", 0, 90, PrinterSupplyKind.Toner)] });
        Assert.False(ledger.KnowsInkOf(_printer));
        for (var i = 1; i < 9; i++) ledger.Note(_printer, At(i * 7, 1, 90) with { Levels = [new("#000000", 0, 90 - (i * 9), PrinterSupplyKind.Toner)] });
        Assert.Empty(ledger.EstimateOf(_printer).Cartridges);
        // The kind is kept across restarts.
        Assert.Equal(PrinterSupplyKind.Toner, Assert.Single(Ledger().CartridgesOf(_printer)).Kind);
    }

    [Fact]
    public void Prices_are_kept_with_their_currency_and_only_for_the_cartridges_of_the_printer()
    {
        PrinterSupply[] supplies = [new("Black XL", PrinterSupplyKind.Ink, ["#000000"], 70, PrinterSupplyState.Good), new("", PrinterSupplyKind.Waste, ["#000000"], 10, PrinterSupplyState.Good)];
        var ledger = Ledger();
        foreach (var (pages, percent) in new[] { (0, 90), (20, 80), (60, 70), (100, 60) }) ledger.Note(_printer, At(pages, pages, percent));
        var costing = new PageCosting(ledger, Prices());

        var cost = Assert.Single(costing.Of(_printer, supplies).Cartridges);
        Assert.Equal(("Black XL", 400, null), (cost.Name, cost.Pages, cost.Price));
        costing.SetPrice(_printer, supplies, cost.Cartridge, 19.99);

        // After a restart, with a printer that is off.
        costing = new(Ledger(), Prices());
        var costs = costing.Of(_printer, []);
        Assert.Equal(new CartridgePrice(19.99, costs.Currency), Assert.Single(costs.Cartridges).Price);
        Assert.Matches("^[A-Z]{3}$", costs.Currency);

        foreach (var amount in new[] { 0, -1, double.NaN, double.PositiveInfinity })
            Assert.Throws<BridgeException>(() => costing.SetPrice(_printer, supplies, cost.Cartridge, amount));
        Assert.Throws<BridgeException>(() => costing.SetPrice(_printer, supplies, "Ink#123456:0", 5));

        costing.SetPrice(_printer, supplies, cost.Cartridge, null);
        Assert.Null(Prices().Of(_printer, cost.Cartridge));
    }

    [Fact]
    public void A_printer_that_was_removed_leaves_no_price()
    {
        var other = Guid.NewGuid();
        var prices = Prices();
        foreach (var printer in new[] { _printer, other }) prices.Set(printer, Black, new(20, "EUR"));
        prices.Forget(_printer);
        Assert.Null(Prices().Of(_printer, Black));
        Assert.NotNull(Prices().Of(other, Black));
        prices.KeepOnly([]);
        Assert.Null(Prices().Of(other, Black));
    }

    [Fact]
    public void A_damaged_file_leaves_what_is_whole()
    {
        File.WriteAllText(Path.Combine(_folder.Root, "cartridge-prices.json"), $$"""
            { "version": 1, "data": { "{{_printer}}": { "{{Black}}": { "amount": 20, "currency": "EUR" }, "a": null, "b": { "amount": -1, "currency": "EUR" }, "c": { "amount": 5 } }, "{{Guid.NewGuid()}}": null } }
            """);
        var prices = Prices();
        Assert.Equal(20, prices.Of(_printer, Black)?.Amount);
        Assert.All(["a", "b", "c"], c => Assert.Null(prices.Of(_printer, c)));
    }

    public void Dispose() => _folder.Dispose();

    private LevelLedger Ledger() => new(new DataFolder(_folder.Root), _ => { });

    private CartridgePrices Prices() => new(new DataFolder(_folder.Root), _ => { });

    private static int? YieldOf((long Pages, int Percent)[] seen) =>
        CartridgeYield.Of([.. seen.Select((s, day) => At(day, s.Pages, s.Percent))]).TryGetValue(Black, out var pages) ? pages : null;

    private static LevelReading At(int day, long pages, int percent) =>
        new(Start.AddDays(day), Start.AddDays(day), pages, PageCounter.Impressions, [new("#000000", 0, percent)]);
}
