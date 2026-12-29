using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Registry;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>Reads the levels of a printer at a number of pages that is certain.</summary>
/// <param name="readSupplies">Asks the printer again. Null when it is at work, or does not answer.</param>
/// <param name="readPages">Null when the printer does not answer.</param>
internal sealed class InkLevelObserver(
    LevelLedger ledger, TimeProvider clock,
    Func<Guid, CancellationToken, Task<IReadOnlyList<PrinterSupply>?>> readSupplies,
    Func<RegisteredPrinter, CancellationToken, Task<PageCount?>> readPages)
{
    /// <param name="pages">Read before the levels.</param>
    /// <param name="at">When that reading began.</param>
    /// <param name="isAtRest">False when a print has started meanwhile.</param>
    /// <param name="isKnown">False when the printer was removed meanwhile.</param>
    public async Task NoteAsync(RegisteredPrinter printer, PageCount pages, DateTimeOffset at, Func<bool> isAtRest, Func<bool> isKnown, CancellationToken cancellationToken)
    {
        if (await readSupplies(printer.Id, cancellationToken) is not { } supplies || CartridgeLevel.Of(supplies) is not { Count: > 0 } levels) return;
        // A page that came out meanwhile, sent by any computer, would make its ink look like that of a cleaning.
        if (await readPages(printer, cancellationToken) != pages || !isAtRest() || !isKnown()) return;
        ledger.Note(printer.Id, new(at, clock.GetUtcNow(), pages.Number, pages.Counter, levels) { Cartridges = supplies.Count(CartridgeLevel.IsCartridge) });
        // Removed meanwhile: nothing of it is kept.
        if (!isKnown()) ledger.Forget(printer.Id);
    }
}
