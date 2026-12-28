using System.Collections.Concurrent;

namespace PrinterApp.App.Printers;

/// <summary>Says when to ask a printer by itself what it can do: some never tell, and must not be asked each time.</summary>
internal sealed class ExaminationPlan(TimeProvider time)
{
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<Guid, long> _last = new();

    /// <summary>True for one caller only; the next one waits.</summary>
    public bool TryBegin(Guid printer)
    {
        var now = time.GetTimestamp();
        if (_last.TryAdd(printer, now)) return true;
        return _last.TryGetValue(printer, out var last) && time.GetElapsedTime(last, now) >= Pause && _last.TryUpdate(printer, now, last);
    }

    /// <summary>It was off, or it is gone: the next time counts as the first.</summary>
    public void Forget(Guid printer) => _last.TryRemove(printer, out _);
}
