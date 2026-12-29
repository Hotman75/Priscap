using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Usage;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Ink;

/// <summary>
/// Keeps the levels of ink and toner of the printers with their number of pages, on this machine only.
/// </summary>
public sealed class LevelLedger
{
    private const int FormatVersion = 1;

    /// <summary>For each printer; beyond, those that teach nothing leave first, then the oldest.</summary>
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

    /// <summary>Raised once what is told of a printer may have changed.</summary>
    internal event Action<Guid>? Changed;

    internal void Note(Guid printer, LevelReading reading)
    {
        if (reading.Levels.Count > 0 && Keep(printer, reading)) Changed?.Invoke(printer);
    }

    /// <returns>False when nothing new was learned.</returns>
    private bool Keep(Guid printer, LevelReading reading)
    {
        lock (_gate)
        {
            RetryReading();
            if (!_readings.TryGetValue(printer, out var known)) _readings[printer] = known = [];
            // Written while the clock was ahead: left there, they would stop everything until that day.
            known.RemoveAll(r => r.Until - reading.Until > Crossing);
            var last = known.LastOrDefault();
            // Readings may cross: one that began before the last is late.
            if (last is not null && reading.Since < last.Until) return false;
            var isSame = last?.IsSameAs(reading) == true;
            if (last is not null && isSame)
            {
                known[^1] = last with { Until = reading.Until };
                if (_saved.TryGetValue(printer, out var saved) && reading.Until - saved < SaveAfter) return false;
            }
            else
            {
                known.Add(reading);
            }
            if (known.Count > _most) LevelCondensing.Condense(known);
            if (known.Count > _most) known.RemoveRange(0, known.Count - _most);
            _saved[printer] = reading.Until;
            Save();
            return !isSame;
        }
    }

    /// <summary>Whether levels of ink were ever kept for it.</summary>
    internal bool KnowsInkOf(Guid printer)
    {
        lock (_gate) return _readings.TryGetValue(printer, out var readings) && readings.Any(r => r.Levels.Any(l => l.IsInk));
    }

    /// <summary>What its pages were last counted with. Null when nothing was kept.</summary>
    internal PageCounter? CounterOf(Guid printer)
    {
        lock (_gate) return _readings.TryGetValue(printer, out var readings) && readings.Count > 0 ? readings[^1].Counter : null;
    }

    /// <summary>All the cartridges that ever told their level, as last seen; those of the last reading first.</summary>
    internal IReadOnlyList<CartridgeLevel> CartridgesOf(Guid printer)
    {
        lock (_gate) return _readings.TryGetValue(printer, out var readings) ? [.. Enumerable.Reverse(readings).SelectMany(r => r.Levels).DistinctBy(l => l.Key)] : [];
    }

    /// <summary>How many cartridges it had when last read, with those that did not tell their level. Zero when not known.</summary>
    internal int CountOf(Guid printer)
    {
        lock (_gate) return _readings.TryGetValue(printer, out var readings) && readings.Count > 0 ? readings[^1].Cartridges : 0;
    }

    /// <summary>How many pages a full cartridge prints, by the key of the cartridge; without those not known yet.</summary>
    internal IReadOnlyDictionary<string, int> YieldsOf(Guid printer)
    {
        lock (_gate) return CartridgeYield.Of(_readings.TryGetValue(printer, out var readings) ? readings : []);
    }

    /// <summary>The cartridges that followed one another, by the key of the cartridge, the oldest first.</summary>
    internal IReadOnlyDictionary<string, IReadOnlyList<Stay>> StaysOf(Guid printer)
    {
        lock (_gate) return CartridgeStays.Of(_readings.TryGetValue(printer, out var readings) ? readings : []);
    }

    /// <summary>The pages it prints each month. Null when it was not followed for long enough.</summary>
    internal double? PaceOf(Guid printer)
    {
        lock (_gate) return PrintingPace.Of(_readings.TryGetValue(printer, out var readings) ? readings : []);
    }

    /// <summary>When its levels were first kept. Null when they never were.</summary>
    internal DateTimeOffset? SinceOf(Guid printer)
    {
        lock (_gate) return _readings.TryGetValue(printer, out var readings) && readings.Count > 0 ? readings[0].Since : null;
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
