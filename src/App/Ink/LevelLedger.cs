using PrinterApp.Bridge.Contract;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Ink;

/// <summary>
/// Keeps the ink levels and the number of pages of the printers that do not count their cleanings,
/// on this machine only.
/// </summary>
public sealed class LevelLedger
{
    private const int FormatVersion = 1;

    /// <summary>For each printer; the oldest leave first.</summary>
    internal const int MostReadings = 4000;

    /// <summary>Readings that say the same are not written each time.</summary>
    private static readonly TimeSpan SaveAfter = TimeSpan.FromMinutes(10);

    /// <summary>More than two readings of the same moment may differ.</summary>
    private static readonly TimeSpan Crossing = TimeSpan.FromMinutes(2);

    private readonly Lock _gate = new();
    private readonly VersionedJsonFile<Dictionary<Guid, List<LevelReading>>> _file;
    private readonly int _most;
    private readonly Action<Exception> _report;
    private readonly Dictionary<Guid, List<LevelReading>> _readings = [];
    private readonly Dictionary<Guid, DateTimeOffset> _saved = [];

    public LevelLedger(DataFolder folder, Action<Exception> report, int most = MostReadings)
    {
        (_report, _most) = (report, most);
        _file = new(folder.PathOf("level-ledger.json"), FormatVersion, report);
        Load();
    }

    internal void Note(Guid printer, LevelReading reading)
    {
        if (reading.Levels.Count == 0) return;
        lock (_gate)
        {
            RetryReading();
            if (!_readings.TryGetValue(printer, out var known)) _readings[printer] = known = [];
            // Written while the clock was ahead: left there, they would stop everything until that day.
            known.RemoveAll(r => r.Until - reading.Until > Crossing);
            var last = known.LastOrDefault();
            // Readings may cross: one that began before the last is late.
            if (last is not null && reading.Since < last.Until) return;
            if (last?.IsSameAs(reading) == true)
            {
                known[^1] = last with { Until = reading.Until };
                if (_saved.TryGetValue(printer, out var saved) && reading.Until - saved < SaveAfter) return;
            }
            else
            {
                known.Add(reading);
            }
            if (known.Count > _most) known.RemoveRange(0, known.Count - _most);
            _saved[printer] = reading.Until;
            Save();
        }
    }

    /// <summary>Whether its levels were ever kept.</summary>
    internal bool Knows(Guid printer)
    {
        lock (_gate) return _readings.TryGetValue(printer, out var readings) && readings.Count > 0;
    }

    internal InkEstimate EstimateOf(Guid printer)
    {
        lock (_gate) return IdleLoss.Of(_readings.TryGetValue(printer, out var readings) ? readings : []);
    }

    public void Forget(Guid printer)
    {
        lock (_gate)
        {
            RetryReading();
            _saved.Remove(printer);
            if (_readings.Remove(printer)) Save();
        }
    }

    /// <summary>Leaves out the printers that were removed.</summary>
    public void KeepOnly(IEnumerable<Guid> printers)
    {
        lock (_gate)
            foreach (var gone in _readings.Keys.Except(printers).ToList()) Forget(gone);
    }

    private void Load()
    {
        foreach (var (printer, stored) in _file.Read() ?? [])
        {
            List<LevelReading> whole = [.. (stored ?? []).Where(r => r is { IsWhole: true })];
            _readings[printer] = _readings.TryGetValue(printer, out var seen) ? [.. whole.Where(r => r.Until < seen[0].Since), .. seen] : whole;
        }
    }

    /// <summary>The file may have been locked at the start: writing without its content would lose it.</summary>
    private void RetryReading()
    {
        if (_file.IsUnread) Load();
    }

    private void Save()
    {
        if (_file.IsUnread) return;
        try
        {
            _file.Write(_readings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _report(ex);
        }
    }
}
