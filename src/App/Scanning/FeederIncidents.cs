using PrinterApp.Storage.Files;

namespace PrinterApp.App.Scanning;

/// <summary>
/// Remembers when each feeder jammed or did not catch its sheets, from one start to the next: once is bad luck,
/// again and again is a feeder that needs cleaning. Whatever the brand: only the outcome of the scans is needed.
/// </summary>
internal sealed class FeederIncidents
{
    private const int FormatVersion = 1;

    /// <summary>More would tell nothing new, and the file stays small.</summary>
    private const int MostKept = 50;

    /// <summary>What is older is forgotten.</summary>
    public static readonly TimeSpan Memory = TimeSpan.FromDays(30);

    /// <summary>After as many pages in a row without trouble, the feeder works again.</summary>
    public const int PagesThatClear = 25;

    /// <summary>Failing again this soon, before any page: the same sheet is still in the way.</summary>
    public static readonly TimeSpan SameIncident = TimeSpan.FromMinutes(10);

    private readonly Lock _gate = new();
    private readonly VersionedJsonFile<List<Record>> _file;
    private readonly TimeProvider _clock;
    private readonly Action<Exception> _report;
    private readonly Dictionary<Guid, Record> _records = [];

    public FeederIncidents(DataFolder folder, TimeProvider clock, Action<Exception> report)
    {
        (_clock, _report) = (clock, report);
        _file = new(folder.PathOf("feeder-incidents.json"), FormatVersion, report);
        Merge(_file.Read());
    }

    /// <param name="pages">Those that came before it.</param>
    /// <returns>How many times it happened lately, this one included.</returns>
    public int Add(Guid printer, int pages)
    {
        lock (_gate)
        {
            RetryReading();
            Clear(printer, pages);
            var now = _clock.GetUtcNow();
            var recent = Recent(printer, now).ToList();
            if (pages == 0 && recent.Count > 0 && now - recent.Max() < SameIncident) return recent.Count;
            var times = recent.Append(now).TakeLast(MostKept).ToList();
            _records[printer] = new(printer, times, PagesSince: 0);
            Save();
            return times.Count;
        }
    }

    /// <summary>Pages that came without trouble.</summary>
    public void AddGood(Guid printer, int pages)
    {
        lock (_gate)
        {
            RetryReading();
            if (pages <= 0 || !_records.ContainsKey(printer)) return;
            Clear(printer, pages);
            Save();
        }
    }

    public void Forget(Guid printer)
    {
        lock (_gate)
        {
            RetryReading();
            if (_records.Remove(printer)) Save();
        }
    }

    /// <summary>Leaves out the printers that were removed while the file was out of reach.</summary>
    public void KeepOnly(IEnumerable<Guid> printers)
    {
        lock (_gate)
            foreach (var gone in _records.Keys.Except(printers).ToList()) Forget(gone);
    }

    private void Clear(Guid printer, int pages)
    {
        if (!_records.TryGetValue(printer, out var record)) return;
        var since = record.PagesSince + pages;
        if (since >= PagesThatClear) _records.Remove(printer);
        else _records[printer] = record with { PagesSince = since };
    }

    /// <summary>A time still to come was noted by a clock that was wrong.</summary>
    private IEnumerable<DateTimeOffset> Recent(Guid printer, DateTimeOffset now) =>
        _records.TryGetValue(printer, out var record) ? record.Times.Where(t => t <= now && now - t <= Memory) : [];

    /// <summary>The file may have been locked at the start: writing without its content would lose it.</summary>
    private void RetryReading()
    {
        if (_file.IsUnread) Merge(_file.Read());
    }

    private void Merge(List<Record>? stored)
    {
        foreach (var record in stored ?? [])
        {
            if (record?.Times is null) continue;
            _records[record.Printer] = _records.TryGetValue(record.Printer, out var seen)
                ? seen with { Times = [.. record.Times.Concat(seen.Times).Order()] } : record;
        }
    }

    private void Save()
    {
        if (_file.IsUnread) return;
        try
        {
            _file.Write([.. _records.Values]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _report(ex);
        }
    }

    /// <param name="PagesSince">Read without trouble since the last incident.</param>
    internal sealed record Record(Guid Printer, List<DateTimeOffset> Times, int PagesSince);
}
