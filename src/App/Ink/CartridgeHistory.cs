using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>Brings together the cartridges that followed one another in a printer and what the user paid for them.</summary>
internal sealed class CartridgeHistory(LevelLedger levels, CartridgePrices prices, PageCosting costs)
{
    /// <param name="supplies">As last read. When they are not known, those of the ledger are used.</param>
    public CartridgeLog Of(Guid printer, IReadOnlyList<PrinterSupply> supplies)
    {
        var stays = levels.StaysOf(printer);
        var known = costs.Of(printer, supplies);
        return new(known.Currency, known.CountsPages, levels.SinceOf(printer)?.ToUnixTimeMilliseconds(),
        [
            .. known.Cartridges.Where(c => stays.ContainsKey(c.Cartridge)).Select(c => Logged(c.Cartridge, c.Name, c.Kind, c.Colors)),
            // What they printed stays true, even when the printer no longer tells of them.
            .. stays.Keys.Except(known.Cartridges.Select(c => c.Cartridge)).Select(CartridgeLevel.OfKey).OfType<CartridgeLevel>()
                .Select(l => Logged(l.Key, "", l.Kind, l.ColorList, isGone: supplies.Count > 0)),
        ]);

        LoggedCartridge Logged(string key, string name, PrinterSupplyKind kind, IReadOnlyList<string> colors, bool isGone = false) =>
            new(key, name, kind, colors, [.. stays[key].Reverse().Select(s => Told(isGone ? Ended(s) : s, PriceOf(printer, key, s)))]);
    }

    /// <param name="since">Of the stay, in milliseconds since 1970.</param>
    /// <param name="amount">Null to forget the price.</param>
    public void SetPrice(Guid printer, IReadOnlyList<PrinterSupply> supplies, string cartridge, long since, double? amount)
    {
        var stay = levels.StaysOf(printer).GetValueOrDefault(cartridge)?.FirstOrDefault(s => s.Since.ToUnixTimeMilliseconds() == since);
        if (stay is null or { IsFirst: true } || !PageCosting.IsPrice(amount)) throw new BridgeException(BridgeErrorCodes.InvalidRequest);
        // The one in place has the price that is asked for everywhere else.
        if (stay.Until is null) costs.SetPrice(printer, supplies, cartridge, amount);
        else prices.SetOld(printer, cartridge, PageCosting.Priced(amount), stay.Since);
    }

    /// <summary>The printer tells of its cartridges, but no longer of this one: it is not said to be in place.</summary>
    private static Stay Ended(Stay stay) => stay.Until is null ? stay with { Until = stay.LastSeen, IsAtLeast = true } : stay;

    /// <summary>The one that was there first may have been bought long before: nothing is told of its price.</summary>
    private PaidPrice? PriceOf(Guid printer, string cartridge, Stay stay) => stay.IsFirst ? null : prices.Of(printer, cartridge, stay);

    private static CartridgeStay Told(Stay stay, PaidPrice? paid)
    {
        var isWhole = stay is { Until: not null, IsAtLeast: false, IsUnsure: false, Pages: > 0 };
        return new(stay.Since.ToUnixTimeMilliseconds(), stay.Until?.ToUnixTimeMilliseconds(), stay.IsFirst, stay.Pages, stay.IsAtLeast, stay.IsUnsure,
            paid?.Price, paid is { IsCarried: true }, isWhole ? paid?.Price.Amount / stay.Pages : null);
    }
}
