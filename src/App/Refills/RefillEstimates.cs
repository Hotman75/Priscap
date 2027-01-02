using PrinterApp.App.Ink;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Refills;

/// <summary>
/// What may be left in a refilled cartridge, for any brand: the pages that the ones before it printed, less those printed since.
/// An estimate: how much was put in is not known.
/// </summary>
internal sealed class RefillEstimates(RefillStore refills, LevelLedger levels, TimeProvider clock)
{
    /// <summary>The share of a full cartridge under which the user is warned.</summary>
    private const double Ending = 0.15;

    public bool HasAny(Guid printer) => refills.Of(printer).Count > 0;

    /// <param name="supplies">What the printer says now.</param>
    /// <param name="pages">What it printed until now. Null when it does not say.</param>
    public RefillGuide Read(Guid printer, IReadOnlyList<PrinterSupply> supplies, PageCount? pages)
    {
        ForgetReplaced(printer, supplies);
        var known = refills.Of(printer);
        var yields = levels.YieldsOf(printer);
        var cartridges = CartridgesOf(supplies)
            .Select(c => new RefillableCartridge(c.Supply, c.Key, FullPagesOf(yields, c.Key), known.GetValueOrDefault(c.Key) is { } refill ? EstimateOf(refill, c.Supply, pages) : null));
        return new([.. cartridges], CanCount(pages));
    }

    /// <exception cref="BridgeException">It is not a cartridge of this printer, or the pages cannot be counted: nothing changed.</exception>
    public void Note(Guid printer, string key, IReadOnlyList<PrinterSupply> supplies, PageCount? pages)
    {
        if (!CanCount(pages)) throw new BridgeException(BridgeErrorCodes.NoAnswer);
        var supply = CartridgesOf(supplies).FirstOrDefault(c => c.Key == key).Supply ?? throw new BridgeException(BridgeErrorCodes.InvalidRequest);
        refills.Set(printer, key, new(clock.GetUtcNow(), pages!.Number, pages.Counter, FullPagesOf(levels.YieldsOf(printer), key), supply.State == PrinterSupplyState.Good));
    }

    public void Stop(Guid printer, string key) => refills.Set(printer, key, null);

    /// <summary>A level that is good again is that of a new cartridge: what was counted for the one before no longer holds.</summary>
    private void ForgetReplaced(Guid printer, IReadOnlyList<PrinterSupply> supplies)
    {
        var known = refills.Of(printer);
        foreach (var (supply, key) in CartridgesOf(supplies))
            if (supply.State == PrinterSupplyState.Good && known.TryGetValue(key, out var refill) && !refill.WasGood) refills.Forget(printer, key);
    }

    private static RefillEstimate EstimateOf(Refill refill, PrinterSupply supply, PageCount? now)
    {
        var since = now is null ? null : refill.PagesAt(now);
        var left = refill.FullPages - since is { } rest ? Math.Max(0, rest) : (long?)null;
        // The printer says that it is good: no warning against it.
        var isEnding = left <= refill.FullPages * Ending && supply.State != PrinterSupplyState.Good;
        return new(refill.At.ToUnixTimeMilliseconds(), since, left is { } pages ? CartridgeYield.Rounded(pages) : null, isEnding);
    }

    private static int? FullPagesOf(IReadOnlyDictionary<string, int> yields, string key) => yields.TryGetValue(key, out var pages) ? pages : null;

    /// <summary>The sum of the standard counters may be in any unit.</summary>
    private static bool CanCount(PageCount? pages) => pages is not null && pages.Counter != PageCounter.Standard;

    /// <summary>With the same keys as the ledger of the levels, in the order of the printer.</summary>
    private static IEnumerable<(PrinterSupply Supply, string Key)> CartridgesOf(IReadOnlyList<PrinterSupply> supplies)
    {
        var places = new Dictionary<(PrinterSupplyKind, string), int>();
        foreach (var supply in supplies.Where(s => CartridgeLevel.IsCartridge(s) && s.Colors.Count > 0))
        {
            var colors = string.Concat(supply.Colors);
            var place = places.GetValueOrDefault((supply.Kind, colors));
            places[(supply.Kind, colors)] = place + 1;
            yield return (supply, new CartridgeLevel(colors, place, 0, supply.Kind).Key);
        }
    }
}
