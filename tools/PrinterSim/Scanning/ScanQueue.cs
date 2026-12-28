using System.Diagnostics;

namespace PrinterApp.PrinterSim.Scanning;

/// <summary>The scans of a device: only one at a time, as on any desktop scanner.</summary>
internal sealed class ScanQueue(TimeSpan pageTime, TimeSpan forgottenAfter)
{
    private const int Kept = 10;

    private readonly Lock _gate = new();
    private readonly List<ScanJob> _jobs = [];
    private TaskCompletionSource _changed = NewSignal();

    /// <summary>From the newest to the oldest.</summary>
    public IReadOnlyList<ScanJob> Jobs
    {
        get
        {
            lock (_gate)
            {
                AbandonForgotten();
                return [.. Enumerable.Reverse(_jobs)];
            }
        }
    }

    public ScanJob? Find(string id) => Jobs.FirstOrDefault(j => j.Id == id);

    /// <returns>Null if another scan is running.</returns>
    public ScanJob? Create(ScanSettings settings, int pageCount)
    {
        lock (_gate)
        {
            AbandonForgotten();
            if (_jobs.Any(j => j.State == ScanJobState.Processing)) return null;
            var now = Stopwatch.GetTimestamp();
            var job = new ScanJob(Guid.NewGuid().ToString(), settings, pageCount, now) { ReadyAt = now + Ticks(pageTime) };
            _jobs.Add(job);
            if (_jobs.Count > Kept) _jobs.RemoveAt(0);
            return job;
        }
    }

    /// <summary>Tells whether the next page is ready.</summary>
    /// <param name="wait">Waits until it is, or until the scan is cancelled.</param>
    public async Task<(ScanJob Job, bool IsReady)> CheckAsync(string id, bool wait, CancellationToken cancel)
    {
        while (true)
        {
            Task changed;
            TimeSpan left;
            lock (_gate)
            {
                var now = Stopwatch.GetTimestamp();
                var job = Change(Current(id) with { LastSeen = now });
                left = Stopwatch.GetElapsedTime(now, job.ReadyAt);
                if (job.State != ScanJobState.Processing || left <= TimeSpan.Zero || !wait) return (job, left <= TimeSpan.Zero);
                changed = _changed.Task;
            }
            await Task.WhenAny(changed, Task.Delay(TimeSpan.FromMilliseconds(Math.Ceiling(left.TotalMilliseconds)), cancel));
            cancel.ThrowIfCancellationRequested();
        }
    }

    /// <returns>The number of the page to give, or null when there is none left: the scan is then completed.</returns>
    public int? TakePage(string id)
    {
        lock (_gate)
        {
            var job = Current(id);
            if (job.State != ScanJobState.Processing) return null;
            if (job.PagesDelivered == job.PageCount)
            {
                Change(job with { State = ScanJobState.Completed });
                return null;
            }
            var delivered = job.PagesDelivered + 1;
            var next = delivered < job.PageCount ? Ticks(pageTime) : 0;
            Change(job with { PagesDelivered = delivered, ReadyAt = Stopwatch.GetTimestamp() + next });
            return delivered;
        }
    }

    /// <returns>False if the scan was already finished.</returns>
    public bool Cancel(string id) => End(id, ScanJobState.Canceled);

    /// <summary>The device itself cannot go on.</summary>
    /// <returns>False if the scan was already finished.</returns>
    public bool Abort(string id) => End(id, ScanJobState.Aborted);

    private bool End(string id, ScanJobState state)
    {
        lock (_gate)
        {
            if (Current(id) is not { State: ScanJobState.Processing } job) return false;
            Change(job with { State = state });
            _changed.SetResult();
            _changed = NewSignal();
            return true;
        }
    }

    private void AbandonForgotten()
    {
        foreach (var job in _jobs.Where(j => j.State == ScanJobState.Processing && Stopwatch.GetElapsedTime(j.LastSeen) > forgottenAfter).ToList())
            Change(job with { State = ScanJobState.Aborted });
    }

    private ScanJob Current(string id) => _jobs.First(j => j.Id == id);

    private ScanJob Change(ScanJob job) => _jobs[_jobs.FindIndex(j => j.Id == job.Id)] = job;

    private static long Ticks(TimeSpan time) => (long)(time.TotalSeconds * Stopwatch.Frequency);

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
