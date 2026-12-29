using PrinterApp.Bridge.Contract;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Ink;

/// <summary>What the user paid for the cartridges of each printer. It stays on this machine.</summary>
public sealed class CartridgePrices
{
    private const int FormatVersion = 1;

    private readonly Lock _gate = new();
    private readonly VersionedJsonFile<Dictionary<Guid, Dictionary<string, CartridgePrice>>> _file;
    private readonly Action<Exception> _report;
    private Dictionary<Guid, Dictionary<string, CartridgePrice>> _prices = [];

    public CartridgePrices(DataFolder folder, Action<Exception> report)
    {
        _report = report;
        _file = new(folder.PathOf("cartridge-prices.json"), FormatVersion, report);
        Load();
    }

    /// <param name="cartridge">The key of the cartridge.</param>
    /// <returns>Null when none was given.</returns>
    public CartridgePrice? Of(Guid printer, string cartridge)
    {
        lock (_gate)
        {
            RetryReading();
            return _prices.GetValueOrDefault(printer)?.GetValueOrDefault(cartridge);
        }
    }

    /// <returns>The keys of the cartridges that have a price.</returns>
    public IReadOnlyList<string> KnownOf(Guid printer)
    {
        lock (_gate)
        {
            RetryReading();
            return [.. _prices.GetValueOrDefault(printer)?.Keys ?? Enumerable.Empty<string>()];
        }
    }

    /// <param name="price">Null to forget it.</param>
    /// <exception cref="IOException">It could not be saved: nothing changed.</exception>
    public void Set(Guid printer, string cartridge, CartridgePrice? price) => Change(printer, prices =>
    {
        if (price is null) prices.Remove(cartridge);
        else prices[cartridge] = price;
    });

    /// <summary>For a printer that was removed: if it cannot be written now, the next start does it.</summary>
    public void Forget(Guid printer)
    {
        try
        {
            Change(printer, prices => prices.Clear());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _report(ex);
        }
    }

    /// <summary>Leaves out the printers that were removed.</summary>
    public void KeepOnly(IEnumerable<Guid> printers)
    {
        lock (_gate)
            foreach (var gone in _prices.Keys.Except(printers).ToList()) Forget(gone);
    }

    private void Change(Guid printer, Action<Dictionary<string, CartridgePrice>> change)
    {
        lock (_gate)
        {
            RetryReading();
            if (_file.IsUnread) throw new IOException("The prices cannot be read.");
            var mine = new Dictionary<string, CartridgePrice>(_prices.GetValueOrDefault(printer) ?? []);
            change(mine);
            var changed = new Dictionary<Guid, Dictionary<string, CartridgePrice>>(_prices) { [printer] = mine };
            if (mine.Count == 0 && changed.Remove(printer) && !_prices.ContainsKey(printer)) return;
            _file.Write(changed);
            _prices = changed;
        }
    }

    private void Load()
    {
        // A damaged file may hold anything.
        _prices = (_file.Read() ?? []).Where(p => p.Value is not null).ToDictionary(
            p => p.Key,
            p => p.Value.Where(c => c.Value is { Currency.Length: 3, Amount: > 0 and <= PageCosting.HighestPrice }).ToDictionary());
    }

    /// <summary>The file may have been locked at the start: writing without its content would lose it.</summary>
    private void RetryReading()
    {
        if (_file.IsUnread) Load();
    }
}
