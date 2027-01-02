using PrinterApp.Storage.Files;

namespace PrinterApp.App.Refills;

/// <summary>The cartridges that the user refilled, for each printer. They stay on this machine.</summary>
internal sealed class RefillStore
{
    private const int FormatVersion = 1;

    private readonly Lock _gate = new();
    private readonly VersionedJsonFile<Dictionary<Guid, Dictionary<string, Refill>>> _file;
    private readonly Action<Exception> _report;
    private Dictionary<Guid, Dictionary<string, Refill>> _refills = [];

    public RefillStore(DataFolder folder, Action<Exception> report)
    {
        _report = report;
        _file = new(folder.PathOf("refilled-cartridges.json"), FormatVersion, report);
        Load();
    }

    /// <returns>By the key of the cartridge.</returns>
    public IReadOnlyDictionary<string, Refill> Of(Guid printer)
    {
        lock (_gate)
        {
            RetryReading();
            return _refills.GetValueOrDefault(printer) ?? [];
        }
    }

    /// <param name="refill">Null forgets it. Those of the other cartridges stay.</param>
    /// <exception cref="IOException">It could not be saved: nothing changed.</exception>
    public void Set(Guid printer, string key, Refill? refill) => Change(all =>
    {
        var changed = new Dictionary<string, Refill>(all.GetValueOrDefault(printer) ?? []);
        if (refill is not null) changed[key] = refill;
        else if (!changed.Remove(key)) return false;
        if (changed.Count == 0) return all.Remove(printer);
        all[printer] = changed;
        return true;
    });

    /// <summary>For a printer that was removed: if it cannot be written now, the next start does it.</summary>
    public void Forget(Guid printer) => Try(() => Change(all => all.Remove(printer)));

    /// <summary>For a cartridge that was replaced: if it cannot be written now, the next reading does it.</summary>
    public void Forget(Guid printer, string key) => Try(() => Set(printer, key, null));

    private void Try(Action change)
    {
        try
        {
            change();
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
            foreach (var gone in _refills.Keys.Except(printers).ToList()) Forget(gone);
    }

    /// <param name="change">Returns false when there is nothing to write.</param>
    private void Change(Func<Dictionary<Guid, Dictionary<string, Refill>>, bool> change)
    {
        lock (_gate)
        {
            RetryReading();
            if (_file.IsUnread) throw new IOException("The refilled cartridges cannot be read.");
            var changed = new Dictionary<Guid, Dictionary<string, Refill>>(_refills);
            if (!change(changed)) return;
            _file.Write(changed);
            _refills = changed;
        }
    }

    // A damaged file may hold anything.
    private void Load() => _refills = (_file.Read() ?? [])
        .Select(p => (p.Key, Value: (p.Value ?? []).Where(r => r.Value is { IsWhole: true }).ToDictionary()))
        .Where(p => p.Value.Count > 0).ToDictionary(p => p.Key, p => p.Value);

    /// <summary>The file may have been locked at the start: writing without its content would lose it.</summary>
    private void RetryReading()
    {
        if (_file.IsUnread) Load();
    }
}
