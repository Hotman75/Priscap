using PrinterApp.Storage.Files;

namespace PrinterApp.App.Upkeep;

/// <summary>The cleanings and the reminders of each printer. They stay on this machine.</summary>
internal sealed class UpkeepStore
{
    private const int FormatVersion = 1;

    private readonly Lock _gate = new();
    private readonly VersionedJsonFile<Dictionary<Guid, UpkeepRecord>> _file;
    private readonly Action<Exception> _report;
    private Dictionary<Guid, UpkeepRecord> _records = [];

    public UpkeepStore(DataFolder folder, Action<Exception> report)
    {
        _report = report;
        _file = new(folder.PathOf("upkeep.json"), FormatVersion, report);
        Load();
    }

    public UpkeepRecord Of(Guid printer)
    {
        lock (_gate)
        {
            RetryReading();
            return _records.GetValueOrDefault(printer) ?? UpkeepRecord.Empty;
        }
    }

    /// <exception cref="IOException">It could not be saved: nothing changed.</exception>
    public UpkeepRecord Change(Guid printer, Func<UpkeepRecord, UpkeepRecord> change)
    {
        lock (_gate)
        {
            RetryReading();
            if (_file.IsUnread) throw new IOException("The care of the printers cannot be read.");
            var record = change(_records.GetValueOrDefault(printer) ?? UpkeepRecord.Empty);
            var changed = new Dictionary<Guid, UpkeepRecord>(_records);
            if (!record.IsEmpty) changed[printer] = record;
            else if (!changed.Remove(printer)) return record;
            _file.Write(changed);
            _records = changed;
            return record;
        }
    }

    /// <summary>For a printer that was removed: if it cannot be written now, the next start does it.</summary>
    public void Forget(Guid printer)
    {
        try
        {
            Change(printer, _ => UpkeepRecord.Empty);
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
            foreach (var gone in _records.Keys.Except(printers).ToList()) Forget(gone);
    }

    private void Load() => _records = (_file.Read() ?? []).Where(p => p.Value is { IsWhole: true }).ToDictionary();

    /// <summary>The file may have been locked at the start: writing without its content would lose it.</summary>
    private void RetryReading()
    {
        if (_file.IsUnread) Load();
    }
}
