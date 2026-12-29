using PrinterApp.App.Ink;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Usage;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class CostComparisonTests : IDisposable
{
    private const string Black = "Ink#000000:0";

    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly TemporaryFolder _folder = new();
    private readonly SetClock _clock = new() { Now = Start };
    private readonly Guid _printer = Guid.NewGuid();

    [Fact]
    public void A_finished_cartridge_tells_what_its_pages_cost()
    {
        var (levels, prices, costs) = Kept((0, 0, 20), (1, 1, 100));
        _clock.Now = Start.AddDays(2);
        prices.Set(_printer, Black, new(20, PageCosting.Currency()));
        foreach (var (day, pages, percent) in new[] { (30, 101L, 50), (60, 201L, 5), (61, 202L, 100), (70, 270L, 80) }) levels.Note(_printer, At(day, pages, percent));
        // The next one costs more: the price of the one before does not move.
        _clock.Now = Start.AddDays(62);
        prices.Set(_printer, Black, new(30, PageCosting.Currency()));

        var log = new CartridgeHistory(levels, prices, costs).Of(_printer, []);
        Assert.Equal(Start.ToUnixTimeMilliseconds(), log.Since);
        var stays = Assert.Single(log.Cartridges).Stays;
        Assert.Equal([68, 200, 0], stays.Select(s => s.Pages));
        Assert.Equal([30, 20, null], stays.Select(s => s.Price?.Amount));
        // The one in place is not finished, and nobody knows what the first had printed.
        Assert.Equal([null, 0.1, null], stays.Select(s => s.PageCost));
    }

    [Fact]
    public void The_price_of_an_old_cartridge_is_its_own()
    {
        var (levels, prices, costs) = Kept((0, 0, 20), (1, 1, 100), (30, 101, 5), (31, 102, 100), (60, 202, 5), (61, 203, 100));
        var history = new CartridgeHistory(levels, prices, costs);
        history.SetPrice(_printer, [], Black, At(31), 25);
        Assert.Equal([null, 25, null, null], Prices(history));
        Assert.Null(prices.Of(_printer, Black));
        Assert.Empty(prices.KnownOf(_printer));

        _clock.Now = Start.AddDays(62);
        history.SetPrice(_printer, [], Black, At(61), 30);
        Assert.Equal(30, prices.Of(_printer, Black)?.Amount);
        history.SetPrice(_printer, [], Black, At(31), 26);
        Assert.Equal([30, 26, null, null], Prices(history));

        // Kept in the file.
        prices = new(new DataFolder(_folder.Root), _ => { }, _clock);
        history = new(levels, prices, new(levels, prices));
        Assert.Equal([30, 26, null, null], Prices(history));
        history.SetPrice(_printer, [], Black, At(31), null);
        Assert.Equal([30, null, null, null], Prices(history));

        Assert.Throws<BridgeException>(() => history.SetPrice(_printer, [], Black, At(0), 5));
        Assert.Throws<BridgeException>(() => history.SetPrice(_printer, [], Black, At(7), 5));
        Assert.Throws<BridgeException>(() => history.SetPrice(_printer, [], "x", At(31), 5));
        Assert.Throws<BridgeException>(() => history.SetPrice(_printer, [], Black, At(31), -5));
    }

    [Fact]
    public void A_price_kept_without_its_date_is_that_of_all_the_cartridges()
    {
        File.WriteAllText(Path.Combine(_folder.Root, "cartridge-prices.json"), $$"""
            { "version": 1, "data": { "{{_printer}}": { "{{Black}}": { "amount": 20, "currency": "EUR" } } } }
            """);
        var (levels, prices, costs) = Kept((0, 0, 20), (1, 1, 100), (30, 101, 5), (31, 102, 100));
        Assert.Equal([20, 20, null], Prices(new(levels, prices, costs)));
        prices.Set(_printer, Black, new(22, "EUR"));
        Assert.Equal([22, 22, null], Prices(new(levels, prices, costs)));
    }

    [Fact]
    public void A_price_typed_before_the_change_was_seen_is_that_of_the_new_cartridge()
    {
        var (levels, prices, costs) = Kept((0, 0, 20), (1, 1, 100), (30, 101, 5));
        CartridgeHistory history = new(levels, prices, costs);
        _clock.Now = Start.AddDays(2);
        prices.Set(_printer, Black, new(20, "EUR"));
        // Bought and put in on that day, but the app was closed until the 40th.
        _clock.Now = Start.AddDays(35);
        prices.Set(_printer, Black, new(30, "EUR"));
        levels.Note(_printer, At(40, 102, 100));
        Assert.Equal([30, 20, null], Prices(history));
        Assert.Equal([false, false, false], Carried(history));

        // Nothing was typed for the next one: the last price is only a guess, until it is given again.
        levels.Note(_printer, At(60, 202, 5));
        levels.Note(_printer, At(61, 203, 100));
        Assert.Equal([30, 30, 20, null], Prices(history));
        Assert.Equal([true, false, false, false], Carried(history));
        _clock.Now = Start.AddDays(62);
        history.SetPrice(_printer, [], Black, At(61), 30);
        Assert.Equal([false, false, false, false], Carried(history));
    }

    [Fact]
    public void A_cartridge_whose_level_is_not_told_is_not_left_out_in_silence()
    {
        PrinterSupply black = new("Black", PrinterSupplyKind.Ink, ["#000000"], 50, PrinterSupplyState.Good), color = black with { Name = "Color", Colors = ["#00FFFF"] };
        var kept = Kept((0, 0, 100), (10, 10, 90), (61, 80, 55));
        kept.Prices.Set(_printer, Black, new(20, PageCosting.Currency()));
        Assert.Equal(CostComparisonState.Ready, Comparing(kept).Of(_printer, [black], false).State);
        // Never told: what a page costs would be too low.
        Assert.Equal(CostComparisonState.Unmeasured, Comparing(kept).Of(_printer, [black, color with { Percent = null }], false).State);
        // A cartridge known before keeps its price and its pages.
        Assert.Equal(CostComparisonState.Ready, Comparing(kept).Of(_printer, [black with { Percent = null }], false).State);
        Assert.Equal(20, Assert.Single(kept.Costs.Of(_printer, [black with { Percent = null }]).Cartridges).Price?.Amount);
        // What is no cartridge changes nothing.
        Assert.Equal(CostComparisonState.Ready, Comparing(kept).Of(_printer, [black, new("Waste", PrinterSupplyKind.Waste, [], null, PrinterSupplyState.Good)], false).State);
    }

    [Fact]
    public void A_cartridge_that_never_told_its_level_is_remembered_while_the_printer_is_off()
    {
        var kept = Kept((0, 0, 100), (10, 10, 90), (61, 80, 55));
        kept.Prices.Set(_printer, Black, new(20, PageCosting.Currency()));
        kept.Levels.Note(_printer, At(62, 80, 55) with { Cartridges = 2 });
        Assert.Equal(CostComparisonState.Unmeasured, Comparing(kept).Of(_printer, [], false).State);
        // Kept in the file.
        var again = new LevelLedger(new DataFolder(_folder.Root), _ => { });
        Assert.Equal(2, again.CountOf(_printer));
        kept.Levels.Note(_printer, At(63, 80, 55) with { Cartridges = 1 });
        Assert.Equal(CostComparisonState.Ready, Comparing(kept).Of(_printer, [], false).State);
    }

    [Fact]
    public void A_cartridge_the_printer_no_longer_tells_of_is_not_said_to_be_in_place()
    {
        var (levels, prices, costs) = Kept((0, 0, 20), (1, 1, 100), (30, 101, 50));
        var history = new CartridgeHistory(levels, prices, costs);
        PrinterSupply other = new("Color", PrinterSupplyKind.Ink, ["#00FFFF"], 50, PrinterSupplyState.Good);
        Assert.Null(Assert.Single(history.Of(_printer, []).Cartridges).Stays[0].Until);
        var stay = Assert.Single(history.Of(_printer, [other]).Cartridges).Stays[0];
        Assert.Equal((At(30), true), (stay.Until!.Value, stay.IsAtLeast));
        Assert.Null(stay.PageCost);
    }

    [Fact]
    public void The_comparison_says_what_it_waits_for()
    {
        Assert.Equal(CostComparisonState.Unmeasured, Comparing(Kept()).Of(_printer, [], false).State);
        var (levels, prices, costs) = Kept((0, 0, 100), (10, 10, 90));
        var comparing = Comparing((levels, prices, costs));
        var early = comparing.Of(_printer, [], false);
        Assert.Equal((CostComparisonState.Early, At(0)), (early.State, early.Since!.Value));
        Assert.Null(early.Spending);
        levels.Note(_printer, At(40, 20, 88));
        Assert.Equal(CostComparisonState.Unpriced, comparing.Of(_printer, [], false).State);
        prices.Set(_printer, Black, new(20, "ZZZ"));
        Assert.Equal(CostComparisonState.Unpriced, comparing.Of(_printer, [], false).State);
        prices.Set(_printer, Black, new(20, PageCosting.Currency()));
        Assert.Equal(CostComparisonState.LevelsTooHigh, comparing.Of(_printer, [], false).State);
        levels.Note(_printer, At(50, 60, 50));
        Assert.Equal(CostComparisonState.Ready, comparing.Of(_printer, [], false).State);
    }

    [Fact]
    public void Offers_are_weighed_against_the_cartridges()
    {
        var comparing = Ready();
        var spending = comparing.Of(_printer, [], false).Spending!;
        // 200 pages for 20: ten cents a page, forty pages a month.
        Assert.Equal((0.1, 40, 4), (Math.Round(spending.PerPage, 3), Math.Round(spending.PagesPerMonth), Math.Round(spending.PerMonth, 1)));
        Assert.Equal(spending.PerPage, Assert.Single(spending.Shares).PerPage);

        Assert.Equal((null, null), Verdicts(comparing, new(3, null, 100, null)));
        var (plan, tank) = Verdicts(comparing, new(3, 50, 100, 0.01));
        Assert.Equal((0, 1), (plan!.MissingPages, Math.Round(plan.SavedPerMonth, 1)));
        // Nine cents a page on forty pages: 3.60 a month.
        Assert.Equal(new TankVerdict(true, 28), tank);
        (plan, tank) = Verdicts(comparing, new(6, 30, 1000, 0.01));
        Assert.Equal((10, -2), (plan!.MissingPages, Math.Round(plan.SavedPerMonth, 1)));
        Assert.Equal(new TankVerdict(true, null), tank);
        Assert.Equal(new TankVerdict(false, null), Verdicts(comparing, new(null, null, 1, 0.2)).Tank);
    }

    [Fact]
    public void Offers_are_kept_and_checked()
    {
        var comparing = Ready();
        CostOffers typed = new(3, 50, null, 0.01);
        comparing.SetOffers(_printer, typed);
        Assert.Equal(typed, Offers().Of(_printer, PageCosting.Currency()));
        Assert.Null(Offers().Of(_printer, "ZZZ").PlanPrice);
        Assert.All(
            new CostOffers[] { new(-1, null, null, null), new(null, 0, null, null), new(null, null, double.NaN, null), new(null, null, null, double.PositiveInfinity) },
            wrong => Assert.Throws<BridgeException>(() => comparing.SetOffers(_printer, wrong)));
        Offers().KeepOnly([_printer]);
        Assert.Equal(typed, Offers().Of(_printer, PageCosting.Currency()));
        Offers().KeepOnly([]);
        Assert.Null(Offers().Of(_printer, PageCosting.Currency()).PlanPrice);
    }

    [Fact]
    public void A_damaged_file_of_offers_leaves_what_is_whole()
    {
        File.WriteAllText(Path.Combine(_folder.Root, "cost-offers.json"), $$"""
            { "version": 1, "data": { "{{_printer}}": { "offers": { "planPrice": 3 }, "currency": "EUR" }, "{{Guid.NewGuid()}}": null, "{{Guid.Empty}}": { "currency": "EUR" } } }
            """);
        Assert.Equal(3, Offers().Of(_printer, "EUR").PlanPrice);
        Assert.Null(Offers().Of(Guid.Empty, "EUR").PlanPrice);
    }

    public void Dispose() => _folder.Dispose();

    private (PlanVerdict? Plan, TankVerdict? Tank) Verdicts(CostComparing comparing, CostOffers typed)
    {
        comparing.SetOffers(_printer, typed);
        var told = comparing.Of(_printer, [], false);
        return (told.Plan, told.Tank);
    }

    private CostComparing Ready()
    {
        var kept = Kept((0, 0, 100), (10, 10, 90), (61, 80, 55));
        kept.Prices.Set(_printer, Black, new(20, PageCosting.Currency()));
        return Comparing(kept);
    }

    private IEnumerable<double?> Prices(CartridgeHistory history) => history.Of(_printer, []).Cartridges[0].Stays.Select(s => s.Price?.Amount);

    private IEnumerable<bool> Carried(CartridgeHistory history) => history.Of(_printer, []).Cartridges[0].Stays.Select(s => s.IsPriceCarried);

    private OfferStore Offers() => new(new DataFolder(_folder.Root), _ => { });

    private CostComparing Comparing((LevelLedger Levels, CartridgePrices Prices, PageCosting Costs) kept) => new(kept.Levels, kept.Costs, Offers());

    private (LevelLedger Levels, CartridgePrices Prices, PageCosting Costs) Kept(params (int Day, long Pages, int Percent)[] seen)
    {
        var levels = new LevelLedger(new DataFolder(_folder.Root), _ => { });
        foreach (var (day, pages, percent) in seen) levels.Note(_printer, At(day, pages, percent));
        var prices = new CartridgePrices(new DataFolder(_folder.Root), _ => { }, _clock);
        return (levels, prices, new(levels, prices));
    }

    private static long At(int day) => Start.AddDays(day).ToUnixTimeMilliseconds();

    private static LevelReading At(int day, long pages, int percent) =>
        new(Start.AddDays(day), Start.AddDays(day), pages, PageCounter.Impressions, [new("#000000", 0, percent)]);
}
