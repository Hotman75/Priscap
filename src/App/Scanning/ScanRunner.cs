using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;
using PrinterApp.Scanning;

namespace PrinterApp.App.Scanning;

/// <summary>Runs one scan at a time and tells how it goes. It goes on whatever becomes of the interface.</summary>
internal sealed class ScanRunner(Action<Exception> report) : IDisposable
{
    /// <summary>Closing the app must stay quick, yet the scanner has to hear that nobody waits any more.</summary>
    private static readonly TimeSpan ClosingPatience = TimeSpan.FromSeconds(3);

    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _closing = new();
    private CancellationTokenSource? _cancel;
    private Task _running = Task.CompletedTask;
    /// <summary>The last one of each desk: what happens on one says nothing of the pages of the other.</summary>
    private readonly SortedDictionary<PageDesk, ScanRun> _runs = [];
    /// <summary>The one in progress, or the last one.</summary>
    private ScanRun? _run;
    private PageDesk? _reserved;

    /// <summary>Raised in order, from any thread.</summary>
    public event Action<ScanActivity>? Changed;

    public ScanActivity Current
    {
        get { lock (_gate) return new([.. _runs.Values]); }
    }

    public bool IsFilling(PageDesk desk)
    {
        lock (_gate) return _reserved == desk || (_cancel is not null && _run?.Desk == desk);
    }

    /// <summary>To call before preparing a scan, so that two cannot start together. Dispose it once started or given up.</summary>
    public IDisposable Reserve(PageDesk desk) => TryReserve(desk) ?? throw new BridgeException(BridgeErrorCodes.AlreadyScanning);

    /// <returns>Null when a scan is prepared or runs.</returns>
    public IDisposable? TryReserve(PageDesk desk)
    {
        lock (_gate)
        {
            if (_reserved is not null || _closing.IsCancellationRequested || _cancel is not null) return null;
            _reserved = desk;
            return new Reservation(this);
        }
    }

    /// <param name="task">Disposed at the end of the scan.</param>
    /// <param name="remember">Given how the scan ended, tells how many times the feeder failed lately.</param>
    public void Start(ScanTask task, PageDesk desk, string printerId, string printerName, ScanSourceChoice source, Func<ScanRun, int> remember)
    {
        lock (_gate)
        {
            if (_closing.IsCancellationRequested) throw new BridgeException(BridgeErrorCodes.Canceled);
            var cancel = _cancel = new();
            Set(new(Guid.NewGuid().ToString("N"), desk, printerId, printerName, source, ScanStage.Scanning, 0, null, null, 0));
            _running = Task.Run(() => RunAsync(task, cancel, remember));
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (_cancel is null || _run is not { Stage: ScanStage.Scanning } run) return;
            Set(run with { Stage = ScanStage.Stopping });
            _cancel.Cancel();
        }
    }

    public void Dismiss(PageDesk desk)
    {
        lock (_gate)
        {
            if (_cancel is not null && _run?.Desk == desk) return;
            if (_runs.Remove(desk)) Tell();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _closing.Cancel();
            _cancel?.Cancel();
        }
        _running.Wait(ClosingPatience);
    }

    private async Task RunAsync(ScanTask task, CancellationTokenSource cancel, Func<ScanRun, int> remember)
    {
        Func<ScanRun, ScanRun> end;
        try
        {
            await task.RunAsync(Count, cancel.Token);
            end = run => run with { Stage = ScanStage.Done };
        }
        catch (Exception ex)
        {
            end = EndOf(ex, cancel.IsCancellationRequested);
        }
        try
        {
            // The pages that came are worth it even when the scan failed.
            await task.TidyAsync(_closing.Token);
        }
        catch (Exception ex)
        {
            // They stay as they came.
            if (!_closing.IsCancellationRequested) report(ex);
        }
        task.Dispose();
        // Writes a file: not under the lock, which the interface may be waiting for.
        var incidents = Latest() is { } read ? Remembered(remember, end(read)) : 0;
        lock (_gate)
        {
            _cancel = null;
            if (_run is { } last)
            {
                var ended = end(last) with { FeederIncidents = incidents };
                // Asked during the last page: whoever wanted to stop must not see things go on by themselves.
                Set(ended.Stage == ScanStage.Done && cancel.IsCancellationRequested ? ended with { Stage = ScanStage.Stopped } : ended);
            }
        }
        cancel.Dispose();
    }

    /// <summary>Whatever happens there, the scan has to end.</summary>
    private int Remembered(Func<ScanRun, int> remember, ScanRun ended)
    {
        try
        {
            return remember(ended);
        }
        catch (Exception ex)
        {
            report(ex);
            return 0;
        }
    }

    private Func<ScanRun, ScanRun> EndOf(Exception ex, bool isStopping)
    {
        switch (ex)
        {
            case OperationCanceledException when isStopping:
                return run => run with { Stage = ScanStage.Stopped };
            case ScanException scan:
                return Failed(HealthReport.Same<ScanProblem>(scan.Error), scan.Code);
            case DocumentException:
                return Failed(ScanProblem.UnreadablePage);
            case IOException or UnauthorizedAccessException:
                report(ex);
                return Failed(ScanProblem.StorageFailed);
            default:
                if (!_closing.IsCancellationRequested) report(ex);
                return Failed(ScanProblem.Unexpected);
        }
    }

    private static Func<ScanRun, ScanRun> Failed(ScanProblem problem, string? code = null) =>
        run => run with { Stage = ScanStage.Failed, Problem = problem, Code = code };

    private ScanRun? Latest()
    {
        lock (_gate) return _run;
    }

    private void Count(int pages)
    {
        lock (_gate)
        {
            if (_run is { } run) Set(run with { PagesRead = run.PagesRead + pages });
        }
    }

    /// <summary>Raised under the lock, so that nobody hears of an old state after a new one.</summary>
    private void Set(ScanRun run)
    {
        _run = _runs[run.Desk] = run;
        Tell();
    }

    private void Tell() => Changed?.Invoke(new([.. _runs.Values]));

    private sealed class Reservation(ScanRunner runner) : IDisposable
    {
        public void Dispose()
        {
            lock (runner._gate) runner._reserved = null;
        }
    }
}
