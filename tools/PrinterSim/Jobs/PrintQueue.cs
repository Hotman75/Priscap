using System.Diagnostics;
using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Documents;

namespace PrinterApp.PrinterSim.Jobs;

/// <summary>The jobs of a printer and the engine that "prints" them, one page at a time.</summary>
public sealed class PrintQueue : IDisposable
{
    /// <summary>Nobody has to call <see cref="Wake"/>: without it, a change is only seen a little later.</summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromMilliseconds(500);

    private readonly Func<PrintJob, int> _deliver;
    private readonly Func<bool> _isStopped;
    private readonly TimeSpan _pageTime;
    private readonly object _gate = new(); // a monitor, as the engine waits on it
    private readonly SortedDictionary<int, PrintJob> _jobs = [];
    private readonly Dictionary<int, long> _lastSeen = [];
    private readonly long _start = Stopwatch.GetTimestamp();
    private bool _disposed;

    /// <param name="deliver">Takes the document of a job and returns its number of impressions.</param>
    /// <param name="isStopped">Whether something prevents the printer from printing right now.</param>
    /// <param name="openJobLimit">After this silence, a job left open is closed.</param>
    public PrintQueue(Func<PrintJob, int> deliver, Func<bool> isStopped, TimeSpan pageTime, TimeSpan openJobLimit)
    {
        (_deliver, _isStopped, _pageTime, OpenJobLimit) = (deliver, isStopped, pageTime, openJobLimit);
        new Thread(Run) { IsBackground = true, Name = "Print engine" }.Start();
    }

    public TimeSpan OpenJobLimit { get; }

    /// <summary>In seconds; IPP does not allow zero.</summary>
    public int UpTime => (int)Stopwatch.GetElapsedTime(_start).TotalSeconds + 1;

    /// <summary>From the oldest to the newest.</summary>
    public IReadOnlyList<PrintJob> Jobs
    {
        get { lock (_gate) return [.. _jobs.Values]; }
    }

    public PrintJob? Find(int id)
    {
        lock (_gate) return _jobs.GetValueOrDefault(id);
    }

    public PrintJob Create(string name, string userName, IppAttributes attributes)
    {
        lock (_gate)
        {
            var job = new PrintJob(_jobs.Count + 1, name, userName, attributes, UpTime);
            _lastSeen[job.Id] = Stopwatch.GetTimestamp();
            return Change(job);
        }
    }

    /// <summary>Gives its document to an open job. A finished job stays as it is.</summary>
    public PrintJob Receive(int id, string format, ReadOnlyMemory<byte> document)
    {
        lock (_gate)
        {
            var job = _jobs[id];
            if (job.IsFinished || job.IsClosed) return job;
            _lastSeen[id] = Stopwatch.GetTimestamp();
            return Change(job with { Format = format, Document = document, DocumentLength = document.Length });
        }
    }

    /// <summary>No other document will come: the job is printed, or aborted if it has none.</summary>
    public PrintJob Close(int id)
    {
        lock (_gate)
        {
            var job = _jobs[id];
            if (job.IsFinished || job.IsClosed) return job;
            job = job with { IsClosed = true, Reasons = ["none"] };
            return job.Document.IsEmpty ? Finish(job, JobState.Aborted, "aborted-by-system") : Change(job);
        }
    }

    /// <returns>False if the job was already finished.</returns>
    public bool Cancel(int id)
    {
        lock (_gate)
        {
            if (_jobs[id].IsFinished) return false;
            Finish(_jobs[id], JobState.Canceled, "job-canceled-by-user");
            return true;
        }
    }

    /// <summary>To be called when the printer stops or starts again.</summary>
    public void Wake()
    {
        lock (_gate) Monitor.PulseAll(_gate);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            Monitor.PulseAll(_gate);
        }
    }

    private PrintJob Change(PrintJob job)
    {
        _jobs[job.Id] = job;
        Monitor.PulseAll(_gate);
        return job;
    }

    private PrintJob Finish(PrintJob job, JobState state, params IReadOnlyList<string> reasons) =>
        Change(job with { State = state, Reasons = reasons, FinishedAt = UpTime, Document = default });

    private void Run()
    {
        while (TakeNext() is { } job) Print(job);
    }

    /// <returns>The next job, now being processed, or null when the queue is disposed.</returns>
    private PrintJob? TakeNext()
    {
        lock (_gate)
        {
            while (!_disposed)
            {
                var wait = CloseForgottenJobs();
                var next = _jobs.Values.FirstOrDefault(j => j.IsClosed && j.State == JobState.Pending);
                if (next is null) Monitor.Wait(_gate, wait);
                else if (WaitUntilReady(next.Id))
                    return Change(_jobs[next.Id] with { State = JobState.Processing, Reasons = ["job-printing"], StartedAt = UpTime });
            }
            return null;
        }
    }

    /// <returns>How long until another job may be forgotten, or less.</returns>
    private TimeSpan CloseForgottenJobs()
    {
        var wait = LongestWait;
        foreach (var job in _jobs.Values.Where(j => !j.IsClosed && !j.IsFinished).ToList())
        {
            var left = OpenJobLimit - Stopwatch.GetElapsedTime(_lastSeen[job.Id]);
            if (left <= TimeSpan.Zero) Close(job.Id);
            else if (left < wait) wait = left;
        }
        // Rounded up: a wait cut to zero milliseconds would spin.
        return TimeSpan.FromMilliseconds(Math.Ceiling(wait.TotalMilliseconds));
    }

    /// <summary>Waits as long as the printer is stopped.</summary>
    /// <returns>False if the job was finished meanwhile, or the queue disposed.</returns>
    private bool WaitUntilReady(int id)
    {
        while (!_disposed && !_jobs[id].IsFinished && _isStopped())
        {
            var job = _jobs[id];
            if (job.Reasons is not ["printer-stopped"])
                Change(job with { State = job.State == JobState.Processing ? JobState.Stopped : job.State, Reasons = ["printer-stopped"] });
            Monitor.Wait(_gate, LongestWait);
        }
        return !_disposed && !_jobs[id].IsFinished;
    }

    private void Print(PrintJob job)
    {
        int impressions;
        try
        {
            impressions = _deliver(job);
        }
        catch (Exception ex)
        {
            // Whatever it is: one document must not stop the engine, and with it all the next jobs.
            string[] reasons = ex is InvalidDocumentException ? ["document-format-error", "aborted-by-system"] : ["aborted-by-system"];
            lock (_gate)
            {
                if (!_jobs[job.Id].IsFinished) Finish(_jobs[job.Id], JobState.Aborted, reasons);
            }
            return;
        }
        lock (_gate)
        {
            if (_jobs[job.Id].IsFinished) return;
            Change(_jobs[job.Id] with { Impressions = impressions });
            while (_jobs[job.Id].ImpressionsCompleted < impressions)
            {
                var interrupted = !WaitForPage(job.Id);
                if (!WaitUntilReady(job.Id)) return;
                var current = _jobs[job.Id];
                Change(current with
                {
                    State = JobState.Processing,
                    Reasons = ["job-printing"],
                    // A page interrupted by a fault is printed again from the start.
                    ImpressionsCompleted = current.ImpressionsCompleted + (interrupted ? 0 : 1),
                });
            }
            Finish(_jobs[job.Id], JobState.Completed, "job-completed-successfully");
        }
    }

    /// <returns>False if something interrupted the page.</returns>
    private bool WaitForPage(int id)
    {
        var start = Stopwatch.GetTimestamp();
        while (true)
        {
            if (_disposed || _jobs[id].IsFinished || _isStopped()) return false;
            var left = _pageTime - Stopwatch.GetElapsedTime(start);
            if (left <= TimeSpan.Zero) return true;
            Monitor.Wait(_gate, TimeSpan.FromMilliseconds(Math.Ceiling(left.TotalMilliseconds)));
        }
    }
}
