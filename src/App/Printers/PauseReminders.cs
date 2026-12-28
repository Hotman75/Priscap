using PrinterApp.Storage.Files;

namespace PrinterApp.App.Printers;

/// <summary>After how many days without printing the user asked to be told, for each printer.</summary>
public sealed class PauseReminders
{
    private const int FormatVersion = 1;
    private const int MostDays = 90;

    /// <summary>The reminders are looked at all the time, and each failure is noted.</summary>
    internal static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(1);

    private readonly Lock _gate = new();
    private readonly VersionedJsonFile<Dictionary<Guid, int>> _file;
    private readonly Action<Exception> _report;
    private readonly TimeProvider _clock;
    private Dictionary<Guid, int> _days;
    private DateTimeOffset _lastRead;

    public PauseReminders(DataFolder folder, Action<Exception> report, TimeProvider? clock = null)
    {
        (_report, _clock) = (report, clock ?? TimeProvider.System);
        _file = new(folder.PathOf("pause-reminders.json"), FormatVersion, report);
        _days = _file.Read() ?? [];
        _lastRead = _clock.GetUtcNow();
    }

    /// <returns>Null when nothing was asked.</returns>
    public int? Of(Guid printer)
    {
        lock (_gate)
        {
            if ((_clock.GetUtcNow() - _lastRead).Duration() >= RetryAfter) RetryReading();
            return _days.TryGetValue(printer, out var days) ? Math.Clamp(days, 1, MostDays) : null;
        }
    }

    /// <param name="days">Null to stop.</param>
    /// <exception cref="IOException">It could not be saved: nothing changed.</exception>
    public void Set(Guid printer, int? days)
    {
        lock (_gate)
        {
            RetryReading();
            if (_file.IsUnread) throw new IOException("The reminders cannot be read.");
            var changed = new Dictionary<Guid, int>(_days);
            if (days is { } wanted) changed[printer] = Math.Clamp(wanted, 1, MostDays);
            else if (!changed.Remove(printer)) return;
            _file.Write(changed);
            _days = changed;
        }
    }

    /// <summary>For a printer that was removed: if it cannot be written now, the next start does it.</summary>
    public void Forget(Guid printer)
    {
        try
        {
            Set(printer, null);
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
            foreach (var gone in _days.Keys.Except(printers).ToList()) Forget(gone);
    }

    /// <summary>The file may have been locked at the start: writing without its content would lose it.</summary>
    private void RetryReading()
    {
        if (!_file.IsUnread) return;
        _lastRead = _clock.GetUtcNow();
        foreach (var (printer, days) in _file.Read() ?? []) _days.TryAdd(printer, days);
    }
}
