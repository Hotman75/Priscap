using PrinterApp.Storage.Files;

namespace PrinterApp.App.Buying;

/// <summary>The references that the user read on the cartridges of each printer. They stay on this machine.</summary>
internal sealed class NotedReferences
{
    private const int FormatVersion = 1;

    private readonly Lock _gate = new();
    private readonly VersionedJsonFile<Dictionary<Guid, Dictionary<string, NotedReference>>> _file;
    private readonly Action<Exception> _report;
    private Dictionary<Guid, Dictionary<string, NotedReference>> _noted = [];

    public NotedReferences(DataFolder folder, Action<Exception> report)
    {
        _report = report;
        _file = new(folder.PathOf("cartridge-references.json"), FormatVersion, report);
        Load();
    }

    /// <returns>By the key of the cartridge.</returns>
    public IReadOnlyDictionary<string, NotedReference> Of(Guid printer)
    {
        lock (_gate)
        {
            RetryReading();
            return _noted.GetValueOrDefault(printer) ?? [];
        }
    }

    /// <param name="references">By the key of the cartridge; null forgets. The others stay as they are.</param>
    /// <exception cref="IOException">They could not be saved: nothing changed.</exception>
    public void Set(Guid printer, IReadOnlyDictionary<string, NotedReference?> references) => Change(all =>
    {
        var changed = new Dictionary<string, NotedReference>(all.GetValueOrDefault(printer) ?? []);
        foreach (var (key, reference) in references)
        {
            if (reference is null) changed.Remove(key);
            else changed[key] = reference;
        }
        if (changed.Count == 0) return all.Remove(printer);
        all[printer] = changed;
        return true;
    });

    /// <summary>For a printer that was removed: if it cannot be written now, the next start does it.</summary>
    public void Forget(Guid printer)
    {
        try
        {
            Change(all => all.Remove(printer));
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
            foreach (var gone in _noted.Keys.Except(printers).ToList()) Forget(gone);
    }

    /// <param name="change">Returns false when there is nothing to write.</param>
    private void Change(Func<Dictionary<Guid, Dictionary<string, NotedReference>>, bool> change)
    {
        lock (_gate)
        {
            RetryReading();
            if (_file.IsUnread) throw new IOException("The references cannot be read.");
            var changed = new Dictionary<Guid, Dictionary<string, NotedReference>>(_noted);
            if (!change(changed)) return;
            _file.Write(changed);
            _noted = changed;
        }
    }

    // A damaged file may hold anything.
    private void Load() => _noted = (_file.Read() ?? [])
        .Select(p => (p.Key, Value: (p.Value ?? []).Where(n => NotedReference.IsWhole(n.Value)).ToDictionary()))
        .Where(p => p.Value.Count > 0).ToDictionary(p => p.Key, p => p.Value);

    /// <summary>The file may have been locked at the start: writing without its content would lose it.</summary>
    private void RetryReading()
    {
        if (_file.IsUnread) Load();
    }
}
