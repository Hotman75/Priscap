using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Usage;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Printers;

/// <summary>
/// Notices the printers that have not printed for long: ink dries in a head that rests. The counter of
/// the printer is compared with the one it had before, so what is printed without this application counts too.
/// </summary>
public sealed class PrintingPauses
{
    private const int FormatVersion = 1;

    /// <summary>From then on it is worth telling, unless the user chose when.</summary>
    public static readonly TimeSpan WorthTelling = TimeSpan.FromDays(30);

    /// <summary>During a pause its end is awaited; a printer that did not answer may be back.</summary>
    private static readonly TimeSpan ReadAgainAfter = TimeSpan.FromHours(1), ReadAgainSoon = TimeSpan.FromMinutes(5);

    /// <summary>Days are told: the file is not written more often than that.</summary>
    private static readonly TimeSpan SaveAfter = TimeSpan.FromDays(1);

    private readonly Lock _gate = new();
    private readonly VersionedJsonFile<List<Count>> _file;
    private readonly TimeProvider _clock;
    private readonly Action<Exception> _report;
    private readonly Func<Guid, int?> _reminderOf;
    private readonly Dictionary<Guid, Count> _counts;
    private readonly Dictionary<Guid, DateTimeOffset> _confirmed = [], _notBefore = [];
    private readonly HashSet<Guid> _reading = [];

    public PrintingPauses(DataFolder folder, TimeProvider clock, Action<Exception> report, Func<Guid, int?>? reminderOf = null)
    {
        (_clock, _report, _reminderOf) = (clock, report, reminderOf ?? (_ => null));
        _file = new(folder.PathOf("printing-pauses.json"), FormatVersion, report);
        _counts = (_file.Read() ?? []).Where(c => c is not null).DistinctBy(c => c.Printer).ToDictionary(c => c.Printer);
    }

    /// <returns>Null when the printer printed lately, or when nothing says that it did not.</returns>
    public PrinterPause? Of(Guid printer)
    {
        lock (_gate)
        {
            // It may have printed since a reading that is too old, or that was made before this start.
            if (!_confirmed.TryGetValue(printer, out var confirmed) || _clock.GetUtcNow() - confirmed > SaveAfter) return null;
            var worthTelling = _reminderOf(printer) is { } days ? TimeSpan.FromDays(days) : WorthTelling;
            return _counts.TryGetValue(printer, out var count) && count.LastSeen - count.Since is var rest && rest >= worthTelling ? new((int)rest.TotalDays, count.IsRead) : null;
        }
    }

    /// <summary>Whether to read the counter now. To follow with <see cref="End"/>.</summary>
    public bool TryBegin(Guid printer)
    {
        lock (_gate)
        {
            // Further than any wait: the clock was put back.
            if (_notBefore.TryGetValue(printer, out var time) && time - _clock.GetUtcNow() is var wait && wait > TimeSpan.Zero && wait <= ReadAgainAfter) return false;
            return _reading.Add(printer);
        }
    }

    public void End(Guid printer, bool hasSucceeded)
    {
        lock (_gate)
        {
            _reading.Remove(printer);
            _notBefore[printer] = _clock.GetUtcNow() + (hasSucceeded && Of(printer) is null ? ReadAgainAfter : ReadAgainSoon);
        }
    }

    /// <returns>Whether there is something new to show.</returns>
    public bool Note(Guid printer, PageCount pages)
    {
        lock (_gate)
        {
            var before = Of(printer);
            RetryReading();
            var now = _clock.GetUtcNow();
            _confirmed[printer] = now;
            // A clock that was wrong would make a pause that never was.
            var isSame = _counts.TryGetValue(printer, out var count) && (count.Pages, count.Counter) == (pages.Number, pages.Counter) && count.Since <= count.LastSeen && count.LastSeen <= now;
            if (!isSame) _counts[printer] = new(printer, pages.Number, pages.Counter, now, now, IsRead: false);
            else if (now - count!.LastSeen >= SaveAfter) _counts[printer] = count with { LastSeen = now };
            if (_counts[printer] != count) Save();
            return Of(printer) != before;
        }
    }

    /// <summary>Said once for each pause.</summary>
    public void MarkRead(Guid printer)
    {
        lock (_gate)
        {
            RetryReading();
            if (!_counts.TryGetValue(printer, out var count) || count.IsRead) return;
            _counts[printer] = count with { IsRead = true };
            Save();
        }
    }

    public void Forget(Guid printer)
    {
        lock (_gate)
        {
            RetryReading();
            _confirmed.Remove(printer);
            _notBefore.Remove(printer);
            if (_counts.Remove(printer)) Save();
        }
    }

    /// <summary>Leaves out the printers that were removed while their counter was being read.</summary>
    public void KeepOnly(IEnumerable<Guid> printers)
    {
        lock (_gate)
            foreach (var gone in _counts.Keys.Except(printers).ToList()) Forget(gone);
    }

    /// <summary>The file may have been locked at the start: writing without its content would lose the pauses.</summary>
    private void RetryReading()
    {
        if (!_file.IsUnread) return;
        foreach (var stored in _file.Read() ?? [])
        {
            if (stored is null) continue;
            if (!_counts.TryGetValue(stored.Printer, out var seen)) _counts[stored.Printer] = stored;
            // Nothing was printed in the meantime: the pause began before.
            else if ((seen.Pages, seen.Counter) == (stored.Pages, stored.Counter)) _counts[stored.Printer] = stored with { LastSeen = seen.LastSeen };
        }
    }

    private void Save()
    {
        if (_file.IsUnread) return;
        try
        {
            _file.Write([.. _counts.Values]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _report(ex);
        }
    }

    /// <param name="Since">When this number was seen for the first time.</param>
    /// <param name="LastSeen">When it was seen for the last time: nothing is known of what came after.</param>
    internal sealed record Count(Guid Printer, long Pages, PageCounter Counter, DateTimeOffset Since, DateTimeOffset LastSeen, bool IsRead);
}
