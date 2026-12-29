using PrinterApp.App.Ink;
using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;
using PrinterApp.Printing.Jobs;
using PrinterApp.Printing.Settings;

namespace PrinterApp.App.Printing;

/// <summary>Runs one print at a time and tells how it goes. It goes on whatever becomes of the interface.</summary>
internal sealed class PrintRunner(Action<Exception> report) : IDisposable
{
    /// <summary>Closing the app must stay quick, yet the printer has to hear that the rest will not come.</summary>
    private static readonly TimeSpan ClosingPatience = TimeSpan.FromSeconds(2);

    private readonly Lock _gate = new();
    private CancellationTokenSource? _cancel;
    private Task _running = Task.CompletedTask;
    private TaskCompletionSource _handedOver = new();
    private PrintRun? _run;
    private bool _isReserved, _isClosing;
    private PrintInterruption _interruption = new();

    /// <summary>Raised in order, from any thread.</summary>
    public event Action<PrintActivity>? Changed;

    /// <summary>Raised with the printer and the sides that came out once a print is over, however it ended, even while the app closes.</summary>
    public event Action<string, PrintEnding, int>? Ended;

    public PrintActivity Current
    {
        get { lock (_gate) return new(_run); }
    }

    /// <summary>To call before preparing a print, so that two cannot start together. Dispose it once started or given up.</summary>
    public IDisposable Reserve() => TryReserve() ?? throw new BridgeException(BridgeErrorCodes.AlreadyPrinting);

    /// <returns>Null when a print is prepared or runs.</returns>
    public IDisposable? TryReserve()
    {
        lock (_gate)
        {
            if (_isReserved || _isClosing || _cancel is not null) return null;
            _isReserved = true;
            return new Reservation(this);
        }
    }

    /// <param name="task">Disposed at the end of the print.</param>
    public void Start(PrintTask task, string printerId, string printerName)
    {
        lock (_gate)
        {
            if (_isClosing) throw new BridgeException(BridgeErrorCodes.Canceled);
            var cancel = _cancel = new();
            _interruption = new();
            _handedOver = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Set(new(Guid.NewGuid().ToString("N"), task.DocumentName, printerId, printerName, PrintStage.Sending, 0, 0, 0, 0, task.PagesToPrint, false, null, null, []));
            _running = Task.Run(() => RunAsync(task, cancel));
        }
    }

    public void Cancel()
    {
        lock (_gate) _cancel?.Cancel();
    }

    public void Dismiss()
    {
        lock (_gate)
        {
            if (_cancel is null && _run is not null) Set(null);
        }
    }

    public void Dispose()
    {
        Task handedOver;
        lock (_gate)
        {
            _isClosing = true;
            if (CanFinishAlone()) return;
            handedOver = _handedOver.Task;
            // All has left and only the answer is missing: leaving now could cut the last page.
            if (_run is not { ToSend: > 0 } run || run.Sent < run.ToSend || run.Stage == PrintStage.Canceling) handedOver = Task.CompletedTask;
        }
        handedOver.Wait(ClosingPatience);
        lock (_gate)
        {
            if (CanFinishAlone()) return;
            _cancel!.Cancel();
        }
        _running.Wait(ClosingPatience);
    }

    /// <summary>Once the printer has everything, it does not need the app any more.</summary>
    private bool CanFinishAlone() => _cancel is null || _run is { IsHandedOver: true, Stage: not PrintStage.Canceling };

    private async Task RunAsync(PrintTask task, CancellationTokenSource cancel)
    {
        Func<PrintRun, PrintRun> end;
        try
        {
            var outcome = await task.RunAsync(new Follower(this), cancel.Token);
            end = run => run with
            {
                Stage = HealthReport.Same<PrintStage>(outcome.Result),
                Printed = outcome.Printed,
                Cause = CauseOf(outcome.Reasons),
                Ignored = Kinds(outcome.Ignored),
            };
        }
        catch (PrintException ex)
        {
            end = run => Failed(run, HealthReport.Same<PrintFailure>(ex.Error)) with { Printed = Math.Max(run.Printed, ex.Printed), Ignored = Kinds(ex.Settings) };
        }
        catch (DocumentException)
        {
            end = run => Failed(run, PrintFailure.DocumentUnreadable);
        }
        catch (Exception ex)
        {
            var isStopping = cancel.IsCancellationRequested;
            var isCanceled = isStopping && ex is OperationCanceledException;
            if (!isCanceled) report(ex);
            // Something broke while canceling: nobody knows what the printer did.
            end = run => isStopping ? run with { Stage = isCanceled ? PrintStage.Canceled : PrintStage.Unknown, Cause = null } : Failed(run, PrintFailure.Unexpected);
        }

        task.Dispose();
        lock (_gate)
        {
            _cancel = null;
            _handedOver.TrySetResult();
            if (_run is { } last)
            {
                var over = end(last);
                Set(over);
                Ended?.Invoke(last.PrinterId, _interruption.EndingOf(over), over.Printed);
            }
        }
        cancel.Dispose();
    }

    private void Follow(PrintProgress progress)
    {
        lock (_gate)
        {
            if (_run is not { } run || _cancel is null) return;
            var next = run with
            {
                Stage = HealthReport.Same<PrintStage>(progress.Phase),
                Sent = progress.Sent,
                ToSend = progress.ToSend,
                Printed = progress.Printed,
                ToPrint = progress.ToPrint,
                IsHandedOver = progress.IsHandedOver,
                Cause = CauseOf(progress.Reasons),
            };
            _interruption.Follow(progress);
            if (next.IsHandedOver) _handedOver.TrySetResult();
            if (next != run) Set(next);
        }
    }

    /// <summary>Raised under the lock, so that nobody hears of an old state after a new one.</summary>
    private void Set(PrintRun? run)
    {
        _run = run;
        Changed?.Invoke(new(run));
    }

    private static PrintRun Failed(PrintRun run, PrintFailure failure) => run with { Stage = PrintStage.Failed, Failure = failure, Cause = null };

    private static JobCauseKind? CauseOf(IReadOnlyList<string> reasons) =>
        JobReasonWords.Main(reasons) is { } cause ? HealthReport.Same<JobCauseKind>(cause) : null;

    private static IReadOnlyList<PrintSettingKind> Kinds(IEnumerable<PrintSetting> settings) =>
        [.. settings.Distinct().Select(s => HealthReport.Same<PrintSettingKind>(s))];

    /// <summary>Tells at once, unlike <see cref="Progress{T}"/>: the last page known counts when a print fails.</summary>
    private sealed class Follower(PrintRunner runner) : IProgress<PrintProgress>
    {
        public void Report(PrintProgress value) => runner.Follow(value);
    }

    private sealed class Reservation(PrintRunner runner) : IDisposable
    {
        public void Dispose()
        {
            lock (runner._gate) runner._isReserved = false;
        }
    }
}
