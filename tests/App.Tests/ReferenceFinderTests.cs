using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Hp;

namespace PrinterApp.App.Tests;

public sealed class ReferenceFinderTests
{
    private const string Black = "#000000", Cyan = "#00FFFF";

    [Fact]
    public async Task The_name_comes_first_and_each_cartridge_gets_its_own_reference()
    {
        var read = await FindAsync([Low("Toner TN-2420", Black), Low("Cyan", Cyan)], Known(new([Black], "HP 1"), new([Cyan], "HP 2")));
        Assert.Equal(["TN-2420", "HP 2"], read.ToBuy.Select(b => b.Reference));
    }

    [Fact]
    public async Task What_the_names_say_is_kept_when_the_printer_does_not_answer()
    {
        var read = await FindAsync([Low("Toner TN-2420", Black), Low("Cyan", Cyan)], new([], HasAnswered: false));
        Assert.Equal(["TN-2420", null], read.ToBuy.Select(b => b.Reference));
        Assert.False(read.HasAnswered);
    }

    [Fact]
    public async Task Two_blacks_are_not_taken_for_each_other()
    {
        var read = await FindAsync([Low("Photo black", Black), Low("Black", Black) with { State = PrinterSupplyState.Good }], Known(new CartridgeReference([Black], "HP 1")));
        Assert.Null(Assert.Single(read.ToBuy).Reference);
    }

    [Fact]
    public async Task What_a_subscription_sends_is_not_to_buy() =>
        Assert.Empty((await FindAsync([Low("Black", Black)], Known(new CartridgeReference([Black], "HP 1", IsSubscribed: true)))).ToBuy);

    [Fact]
    public async Task The_printer_is_not_asked_when_nothing_is_low()
    {
        var read = await ReferenceFinder.FindAsync([Low("Black", Black) with { State = PrinterSupplyState.Good }], () => throw new InvalidOperationException());
        Assert.Empty(read.ToBuy);
    }

    private static Task<SupplyReferences> FindAsync(IReadOnlyList<PrinterSupply> supplies, CartridgeReferences more) =>
        ReferenceFinder.FindAsync(supplies, () => Task.FromResult(more));

    private static CartridgeReferences Known(params CartridgeReference[] known) => new(known, HasAnswered: true);

    private static PrinterSupply Low(string name, params string[] colors) => new(name, PrinterSupplyKind.Ink, colors, 10, PrinterSupplyState.Low);
}
