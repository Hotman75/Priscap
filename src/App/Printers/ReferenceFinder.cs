using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Hp;
using PrinterApp.Devices.Status;

namespace PrinterApp.App.Printers;

/// <summary>Finds what to ask for in a shop: in the name of the cartridge for any brand, then in what the maker adds.</summary>
internal static class ReferenceFinder
{
    public static bool IsToReplace(PrinterSupply supply) => HasCartridge(supply) && supply.State is (PrinterSupplyState.Low or PrinterSupplyState.Empty);

    /// <param name="readMore">Only asked when there is something to replace.</param>
    public static async Task<SupplyReferences> FindAsync(IReadOnlyList<PrinterSupply> supplies, Func<Task<CartridgeReferences>> readMore)
    {
        if (!supplies.Any(IsToReplace)) return new([], HasAnswered: true);
        var more = await readMore();
        return new(
            [.. from supply in supplies.Where(IsToReplace)
                let own = OwnOf(supply, supplies, more.Known)
                where own is not { IsSubscribed: true }
                select new SupplyToBuy(supply, SupplyReference.InName(supply.Name) ?? own?.Reference)],
            more.HasAnswered);
    }

    /// <summary>Nothing when two cartridges have the same colors, such as black and photo black: one could be taken for the other.</summary>
    internal static CartridgeReference? OwnOf(PrinterSupply supply, IReadOnlyList<PrinterSupply> supplies, IReadOnlyList<CartridgeReference> known)
    {
        var isAlone = supplies.Count(s => HasCartridge(s) && s.Colors.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(supply.Colors)) == 1;
        return isAlone && known.Where(k => k.IsFor(supply.Colors)).ToList() is [var only] ? only : null;
    }

    private static bool HasCartridge(PrinterSupply supply) => supply.Kind is PrinterSupplyKind.Ink or PrinterSupplyKind.Toner;
}
