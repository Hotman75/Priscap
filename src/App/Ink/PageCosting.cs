using System.Globalization;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>Brings together how long the cartridges of a printer last and what the user paid for them.</summary>
internal sealed class PageCosting(LevelLedger levels, CartridgePrices prices)
{
    /// <summary>Enough for any cartridge in any currency.</summary>
    internal const double HighestPrice = 100_000_000;

    /// <param name="supplies">As last read. When they are not known, those of the ledger are used.</param>
    /// <param name="isCounterMissing">The printer was asked for its number of pages, and did not tell it.</param>
    public PageCosts Of(Guid printer, IReadOnlyList<PrinterSupply> supplies, bool isCounterMissing = false)
    {
        var yields = levels.YieldsOf(printer);
        var countsPages = levels.CounterOf(printer) is { } counter ? counter != PageCounter.Standard : !isCounterMissing;
        return new(Currency(), countsPages, [.. CartridgesOf(printer, supplies).Select(c => new CartridgeCost(
            c.Level.Key, c.Name, c.Level.Kind, c.Level.ColorList,
            yields.TryGetValue(c.Level.Key, out var pages) ? pages : null, prices.Of(printer, c.Level.Key)))]);
    }

    /// <param name="amount">Null to forget the price.</param>
    public void SetPrice(Guid printer, IReadOnlyList<PrinterSupply> supplies, string cartridge, double? amount)
    {
        var isKnown = CartridgesOf(printer, supplies).Any(c => c.Level.Key == cartridge);
        if (!isKnown || amount is not (null or (> 0 and <= HighestPrice))) throw new BridgeException(BridgeErrorCodes.InvalidRequest);
        prices.Set(printer, cartridge, amount is { } price ? new(price, Currency()) : null);
    }

    private List<(CartridgeLevel Level, string Name)> CartridgesOf(Guid printer, IReadOnlyList<PrinterSupply> supplies) =>
        CartridgeLevel.NamedOf(supplies).ToList() is { Count: > 0 } now ? now
        : levels.LastOf(printer) is { Count: > 0 } last ? [.. last.Select(l => (l, ""))]
        // Its levels were never kept, but the user gave prices.
        : [.. prices.KnownOf(printer).Select(CartridgeLevel.OfKey).OfType<CartridgeLevel>().Select(l => (l, ""))];

    /// <summary>A computer set to no country has no currency: the code of the standard for that is given.</summary>
    private static string Currency() =>
        RegionInfo.CurrentRegion.ISOCurrencySymbol is { Length: 3 } code && code.All(char.IsAsciiLetterUpper) ? code : "XXX";
}
