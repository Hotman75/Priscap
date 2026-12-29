using PrinterApp.Bridge.Contract;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Ink;

/// <summary>
/// Keeps the ink counters of the printers through time, on this machine only: one total never tells
/// what makes a printer clean itself, two readings around an event do.
/// </summary>
public sealed class InkLedger
{
    private const int FormatVersion = 1;

    /// <summary>For each printer. Years of a home; the oldest leave first.</summary>
    internal const int MostReadings = 4000;

    /// <summary>Readings may cross: one that ends after a newer one is late, not a counter that was reset.</summary>
    private static readonly TimeSpan Crossing = TimeSpan.FromMinutes(2);

    /// <summary>Counters that have not moved so soon after a page are late: they tell nothing yet.</summary>
    private static readonly TimeSpan Late = TimeSpan.FromMinutes(1);

    /// <summary>Counters that stay the same are not written each time.</summary>
    private static readonly TimeSpan SaveAfter = TimeSpan.FromMinutes(10);

    private readonly Lock _gate = new();
    private readonly VersionedJsonFile<Dictionary<Guid, List<InkReading>>> _file;
    private readonly int _most;
    private readonly Action<Exception> _report;
    private readonly Dictionary<Guid, List<InkReading>> _readings;
    private readonly Dictionary<Guid, DateTimeOffset> _saved = [];

    public InkLedger(DataFolder folder, Action<Exception> report, int most = MostReadings)
    {
        (_report, _most) = (report, most);
        _file = new(folder.PathOf("ink-ledger.json"), FormatVersion, report);
        _readings = _file.Read() ?? [];
    }

    internal void Note(Guid printer, InkReading reading)
    {
        lock (_gate)
        {
            RetryReading();
            if (!_readings.TryGetValue(printer, out var known)) _readings[printer] = known = [];
            var last = known.LastOrDefault();
            if (last is not null && (reading.Until - last.Until).Duration() < Crossing && reading.IsBehind(last)) return;
            // Known from an earlier start of the application.
            reading = reading with { PrintedAt = Latest(reading.PrintedAt, last?.LastPrintedAt), InterruptedAt = last?.InterruptedAt, UnclearAt = last?.UnclearAt };
            var isSame = last?.HasSameCounters(reading) == true;
            if (isSame && last?.Prints is { Ended: { } ended, Pages: > 0 } && reading.Until - ended < Late) return;
            if (isSame && !MayHaveRestarted(last!, reading))
            {
                // Why these counters moved was told by the first reading: only what may explain the next move is updated.
                known[^1] = last! with { Until = Later(last.Until, reading.Until), PrintedLater = reading.PrintedAt == last.PrintedAt ? null : reading.PrintedAt, Prints = null };
                // The reading that ends the measure of a print is worth writing: the application may be closed next.
                if (last.Prints is null && reading.PrintedAt == last.LastPrintedAt && IsSettled(last) == IsSettled(known[^1]) && _saved.TryGetValue(printer, out var saved) && (reading.Until - saved).Duration() < SaveAfter) return;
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

    /// <summary>Written at once: the application may be closed before the counters are read again.</summary>
    /// <param name="ending">Null when it only begins.</param>
    /// <param name="pages">Printed sides that came out, told when it is over.</param>
    internal void NotePrint(Guid printer, DateTimeOffset at, PrintEnding? ending = null, long pages = 0)
    {
        lock (_gate)
        {
            RetryReading();
            // Without a reading before it, nothing will be computed from this print.
            if (!_readings.TryGetValue(printer, out var known) || known.LastOrDefault() is not { } last) return;
            known[^1] = last with
            {
                PrintedLater = Latest(last.LastPrintedAt, at),
                InterruptedAt = ending == PrintEnding.Interrupted ? at : last.InterruptedAt,
                UnclearAt = ending == PrintEnding.Unclear ? at : last.UnclearAt,
                Prints = ending is null ? last.Prints is { } earlier ? earlier with { Ended = null } : new(at, null, 0, last.LastPrintedAt) : last.Prints is { } prints ? prints with { Ended = at, Pages = prints.Pages + pages } : null,
            };
            Save();
        }
    }

    internal IReadOnlyList<InkSpending> SpendingOf(Guid printer)
    {
        lock (_gate) return _readings.TryGetValue(printer, out var readings) ? [.. InkCauses.Of(readings)] : [];
    }

    /// <summary>The prints of this application, the oldest first.</summary>
    internal IReadOnlyList<PrintInk> PrintsOf(Guid printer)
    {
        lock (_gate) return _readings.TryGetValue(printer, out var readings) ? [.. PrintInkMeter.Of(readings)] : [];
    }

    /// <summary>What can be told of the last prints of this application.</summary>
    internal InkOfPrints ReportOf(Guid printer, DateTimeOffset now)
    {
        lock (_gate) return PrintInkReport.Of(PrintsOf(printer), _readings.GetValueOrDefault(printer)?.LastOrDefault(), IsSettled(printer), now);
    }

    /// <summary>Reading again would tell nothing more of the last print. True for a printer that does not count its ink.</summary>
    internal bool IsSettled(Guid printer)
    {
        lock (_gate) return !_readings.TryGetValue(printer, out var known) || known.LastOrDefault() is not { } last || IsSettled(last);
    }

    /// <summary>What a printer uses when it is turned on must not be put on what came before.</summary>
    private static bool MayHaveRestarted(InkReading last, InkReading reading) => reading.OnSince is { } on ? on > last.Until : last.OnSince is not null;

    private static bool IsSettled(InkReading reading) => reading.LastPrintedAt is not { } print || reading.IsSettledAfter(print);

    /// <summary>What the readings of a printer tell so far.</summary>
    internal InkSummary SummaryOf(Guid printer)
    {
        lock (_gate) return InkSummary.Of(_readings.TryGetValue(printer, out var readings) ? readings : []);
    }

    public void Forget(Guid printer)
    {
        lock (_gate)
        {
            RetryReading();
            if (_readings.Remove(printer)) Save();
        }
    }

    /// <summary>Leaves out the printers that were removed.</summary>
    public void KeepOnly(IEnumerable<Guid> printers)
    {
        lock (_gate)
            foreach (var gone in _readings.Keys.Except(printers).ToList()) Forget(gone);
    }

    /// <summary>The file may have been locked at the start: writing without its content would lose it.</summary>
    private void RetryReading()
    {
        if (!_file.IsUnread) return;
        foreach (var (printer, stored) in _file.Read() ?? [])
            _readings[printer] = _readings.TryGetValue(printer, out var seen) ? [.. stored.Where(s => s.Until < seen[0].Since), .. seen] : stored;
    }

    private static DateTimeOffset? Latest(DateTimeOffset? a, DateTimeOffset? b) => a is { } one && b is { } other ? Later(one, other) : a ?? b;

    private static DateTimeOffset Later(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;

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
