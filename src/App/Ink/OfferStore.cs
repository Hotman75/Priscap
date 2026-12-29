using PrinterApp.Bridge.Contract;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Ink;

/// <summary>The offers that the user compares with the cartridges of each printer. They stay on this machine.</summary>
internal sealed class OfferStore
{
    private const int FormatVersion = 1;

    private readonly Lock _gate = new();
    private readonly VersionedJsonFile<Dictionary<Guid, StoredOffers>> _file;
    private readonly Action<Exception> _report;
    private Dictionary<Guid, StoredOffers> _offers = [];

    public OfferStore(DataFolder folder, Action<Exception> report)
    {
        _report = report;
        _file = new(folder.PathOf("cost-offers.json"), FormatVersion, report);
        Load();
    }

    /// <param name="currency">Offers typed in another one are left out.</param>
    public CostOffers Of(Guid printer, string currency)
    {
        lock (_gate)
        {
            RetryReading();
            return _offers.GetValueOrDefault(printer) is { } stored && stored.Currency == currency ? stored.Offers : None;
        }
    }

    /// <exception cref="IOException">They could not be saved: nothing changed.</exception>
    public void Set(Guid printer, CostOffers offers, string currency) => Change(changed =>
    {
        if (offers == None) return changed.Remove(printer);
        changed[printer] = new(offers, currency);
        return true;
    });

    /// <summary>For a printer that was removed: if it cannot be written now, the next start does it.</summary>
    public void Forget(Guid printer)
    {
        try
        {
            Change(changed => changed.Remove(printer));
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
            foreach (var gone in _offers.Keys.Except(printers).ToList()) Forget(gone);
    }

    private static CostOffers None { get; } = new(null, null, null, null);

    /// <param name="change">Returns false when there is nothing to write.</param>
    private void Change(Func<Dictionary<Guid, StoredOffers>, bool> change)
    {
        lock (_gate)
        {
            RetryReading();
            if (_file.IsUnread) throw new IOException("The offers cannot be read.");
            var changed = new Dictionary<Guid, StoredOffers>(_offers);
            if (!change(changed)) return;
            _file.Write(changed);
            _offers = changed;
        }
    }

    // A damaged file may hold anything.
    private void Load() => _offers = (_file.Read() ?? [])
        .Where(o => o.Value is { Currency.Length: 3, Offers: not null } && CostComparing.IsValid(o.Value.Offers)).ToDictionary();

    /// <summary>The file may have been locked at the start: writing without its content would lose it.</summary>
    private void RetryReading()
    {
        if (_file.IsUnread) Load();
    }

    internal sealed record StoredOffers(CostOffers Offers, string Currency);
}
