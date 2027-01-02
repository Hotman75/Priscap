using System.Collections.Concurrent;
using PrinterApp.App.Ink;
using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Hp;
using PrinterApp.Devices.Status;

namespace PrinterApp.App.Buying;

/// <summary>
/// What to ask for in a shop, for any brand: what the printer says, otherwise what the user read on the cartridge.
/// Nothing is guessed from the model: the references change from one country to another.
/// </summary>
internal sealed class BuyingGuides(NotedReferences noted, TimeProvider clock)
{
    /// <summary>What each printer said before it was turned off.</summary>
    private readonly ConcurrentDictionary<Guid, IReadOnlyList<PrinterSupply>> _last = [];

    /// <param name="supplies">What the printer said last. Empty while it is off.</param>
    /// <param name="more">What its maker adds.</param>
    public BuyingGuide Read(Guid printer, string? model, IReadOnlyList<PrinterSupply> supplies, CartridgeReferences more)
    {
        supplies = LastOf(printer, supplies);
        var known = noted.Of(printer);
        var choices = SuppliesOf(supplies, known).Select(s =>
        {
            var own = CartridgeLevel.IsCartridge(s.Supply) ? ReferenceFinder.OwnOf(s.Supply, supplies, more.Known) : null;
            if (own is { IsSubscribed: true }) return new SupplyChoice(s.Supply, s.Key, null, null, IsSubscribed: true);
            if ((SupplyReference.InName(s.Supply.Name) ?? own?.Reference) is { } told) return new SupplyChoice(s.Supply, s.Key, told, null, IsSubscribed: false);
            var written = known.GetValueOrDefault(s.Key);
            return new SupplyChoice(s.Supply, s.Key, written?.Reference, written?.At.ToUnixTimeMilliseconds(), IsSubscribed: false);
        }).ToList();
        return new(
            [.. choices.Where(c => c.Supply.Kind != PrinterSupplyKind.Drum)],
            [.. choices.Where(c => c.Supply.Kind == PrinterSupplyKind.Drum)],
            more.HasAnswered,
            MakerSites.Of(model)?.Site);
    }

    /// <summary>The same, with what the user wrote down for the cartridges whose reference the printer does not give.</summary>
    public SupplyReferences Complete(Guid printer, IReadOnlyList<PrinterSupply> supplies, SupplyReferences told)
    {
        var known = noted.Of(printer);
        var keys = SuppliesOf(supplies, known).ToList();
        return told with
        {
            ToBuy = [.. told.ToBuy.Select(b => b.Reference is not null ? b
                : b with { Reference = keys.Where(k => ReferenceEquals(k.Supply, b.Supply)).Select(k => known.GetValueOrDefault(k.Key)?.Reference).FirstOrDefault() })],
        };
    }

    /// <exception cref="BridgeException">One of them is not a cartridge of this printer: nothing changed.</exception>
    public void Note(Guid printer, IReadOnlyList<PrinterSupply> supplies, IReadOnlyList<ReferenceNoted> references)
    {
        // The printer may have been turned off while the user was typing.
        supplies = LastOf(printer, supplies);
        var known = noted.Of(printer);
        var current = SuppliesOf(supplies, known).ToDictionary(s => s.Key, s => s.Supply);
        foreach (var (key, kept) in known) current.TryAdd(key, kept.Supply);
        var changed = new Dictionary<string, NotedReference?>();
        foreach (var (key, typed) in references)
        {
            if (key is null || !current.TryGetValue(key, out var supply)) throw new BridgeException(BridgeErrorCodes.InvalidRequest);
            var reference = NotedReference.Clean(typed);
            // The same one keeps the day it was written down.
            if (reference is not null && known.GetValueOrDefault(key)?.Reference == reference) continue;
            changed[key] = reference is null ? null : new(supply.Name, supply.Kind, supply.Colors, reference, clock.GetUtcNow(), supplies.Count(s => IsSameKind(s, supply)) == 1);
        }
        if (changed.Count > 0) noted.Set(printer, changed);
    }

    private IReadOnlyList<PrinterSupply> LastOf(Guid printer, IReadOnlyList<PrinterSupply> supplies)
    {
        if (supplies.Count == 0) return _last.GetValueOrDefault(printer) ?? [];
        return _last[printer] = supplies;
    }

    private static IEnumerable<(PrinterSupply Supply, string Key)> SuppliesOf(IReadOnlyList<PrinterSupply> supplies, IReadOnlyDictionary<string, NotedReference> known)
    {
        var sold = supplies.Where(s => CartridgeLevel.IsCartridge(s) || s.Kind == PrinterSupplyKind.Drum).ToList();
        return sold.Count == 0
            ? known.OrderBy(n => n.Key, StringComparer.Ordinal).Select(n => (n.Value.Supply, n.Key))
            : sold.Select((supply, index) => (supply, KeyOf(supply, sold.Take(index).Count(s => IsSameKind(s, supply) && s.Name == supply.Name), sold, known)));
    }

    /// <summary>
    /// With the name that the printer gives: a printer may have two blacks, tell them in another order, or lose one of them,
    /// and the reference of one must never be shown for the other.
    /// </summary>
    private static string KeyOf(PrinterSupply supply, int place, List<PrinterSupply> sold, IReadOnlyDictionary<string, NotedReference> known)
    {
        var key = $"{supply.Kind}{string.Concat(supply.Colors)}:{place}:{supply.Name}";
        if (known.ContainsKey(key) || sold.Count(s => IsSameKind(s, supply)) > 1) return key;
        // The name changes with the language of the printer.
        return known.Where(n => n.Value.WasAlone && IsSameKind(n.Value.Supply, supply)).Select(n => n.Key).FirstOrDefault(key);
    }

    private static bool IsSameKind(PrinterSupply one, PrinterSupply other) => one.Kind == other.Kind && one.Colors.SequenceEqual(other.Colors);
}
