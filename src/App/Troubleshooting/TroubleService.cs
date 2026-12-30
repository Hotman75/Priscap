using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Queues;
using PrinterApp.Devices.Registry;

namespace PrinterApp.App.Troubleshooting;

/// <summary>Looks for what prevents a printer from printing, one thing at a time, and repairs what the user agrees to.</summary>
public sealed class TroubleService
{
    /// <summary>Long enough for the system to try a document again, or to finish deleting it.</summary>
    internal TimeSpan SecondLook { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>A document that failed while it prints often gets through at the next try.</summary>
    internal TimeSpan LongLook { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>A document that has just failed is looked at once more.</summary>
    private const int MostLooks = 3;

    private readonly PrintersService _printers;
    private readonly DeviceNetwork _network;
    private readonly IPrintQueues _system;
    private readonly PrinterQueues _queues;
    private readonly Action<Exception> _report;
    private readonly Lock _gate = new();

    /// <summary>What was repaired since the start, the only thing that can be undone.</summary>
    private readonly HashSet<(string Queue, TroubleCause Cause)> _repaired = [];

    public TroubleService(PrintersService printers, DeviceNetwork network, IPrintQueues queues, Action<Exception> report)
    {
        (_printers, _network, _system, _report) = (printers, network, queues, report);
        _queues = new(queues, network, printers);
    }

    public Task<TroubleFinding> CheckAsync(TroubleCheck check, CancellationToken cancellationToken) => check.Step switch
    {
        TroubleStep.Network => Task.FromResult(_network.IsConnected() ? new(TroubleOutcome.Fine) : Of(TroubleCause.NoNetwork)),
        TroubleStep.Printer => CheckPrinterAsync(check.Id, cancellationToken),
        TroubleStep.Message => Task.FromResult(CheckMessage(check.Id)),
        TroubleStep.Queue => CheckQueuesAsync(check.Id, true, cancellationToken),
        TroubleStep.Windows => CheckQueuesAsync(check.Id, false, cancellationToken),
        _ => throw new BridgeException(BridgeErrorCodes.InvalidRequest),
    };

    /// <summary>Does exactly what the user agreed to, after making sure that it is still what is needed.</summary>
    public Task<TroubleRepairResult> RepairAsync(TroubleRepair repair, CancellationToken cancellationToken) =>
        ChangeAsync(repair, queue => repair.Cause switch
        {
            TroubleCause.QueuePaused when queue.IsPaused => () => _system.SetPaused(queue.Name, false),
            TroubleCause.MarkedOffline when queue.IsMarkedOffline => () => _system.SetMarkedOffline(queue.Name, false),
            // The system reuses its numbers: the name and the moment have to match too.
            TroubleCause.DocumentBlocked when repair.Document is { } agreed
                && queue.Documents.Any(d => d.Number == agreed.Number && d.Name == agreed.Name && d.Sent == agreed.Sent && d.HasFailed)
                => () => _system.Delete(queue.Name, agreed.Number),
            _ => null,
        }, () =>
        {
            if (repair.Cause != TroubleCause.DocumentBlocked) _repaired.Add((repair.Queue, repair.Cause));
        }, cancellationToken);

    public Task<TroubleRepairResult> UndoAsync(TroubleRepair repair, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_repaired.Contains((repair.Queue, repair.Cause))) return Task.FromResult(new TroubleRepairResult(TroubleRepairOutcome.Changed));
        }
        return ChangeAsync(repair, queue => repair.Cause switch
        {
            TroubleCause.QueuePaused when !queue.IsPaused => () => _system.SetPaused(queue.Name, true),
            TroubleCause.MarkedOffline when !queue.IsMarkedOffline => () => _system.SetMarkedOffline(queue.Name, true),
            _ => null,
        }, () => _repaired.Remove((repair.Queue, repair.Cause)), cancellationToken);
    }

    private async Task<TroubleFinding> CheckPrinterAsync(string id, CancellationToken cancellationToken)
    {
        var before = _printers.Find(id).Addresses;
        await _printers.RefreshAsync(id, cancellationToken);
        var printer = _printers.Find(id);
        if (HealthOf(printer).State == HealthState.Unreachable) return Of(TroubleCause.NoAnswer);
        var hasMoved = before.Count > 0 && printer.Addresses.Count > 0 && !printer.Addresses.Any(before.Contains);
        return new(TroubleOutcome.Fine, hasMoved ? TroubleNote.AddressChanged : null);
    }

    private TroubleFinding CheckMessage(string id)
    {
        var health = HealthOf(_printers.Find(id));
        var isStopped = health.State == HealthState.Stopped || !health.AcceptsJobs || health.Causes.Any(c => c.Severity == HealthSeverity.Blocking);
        if (isStopped) return Of(TroubleCause.PrinterMessage);
        return health.State is HealthState.Ready or HealthState.Busy ? new(TroubleOutcome.Fine) : new(TroubleOutcome.Skipped, TroubleNote.Untold);
    }

    private async Task<TroubleFinding> CheckQueuesAsync(string id, bool isForDocuments, CancellationToken cancellationToken)
    {
        var printer = _printers.Find(id);
        try
        {
            var queues = await _queues.OfAsync(printer, cancellationToken);
            if (queues.Count == 0) return new(TroubleOutcome.Skipped, TroubleNote.NotInSystem);
            if (!isForDocuments) return QueueDiagnosis.OfSetup(queues);
            if (!QueueDiagnosis.MayBePassing(queues) && !QueueDiagnosis.IsAboutToPrint(queues)) return QueueDiagnosis.OfQueue(queues, queues);
            for (var look = 2; ; look++)
            {
                await Task.Delay(QueueDiagnosis.IsTryingAgain(queues) ? LongLook : SecondLook, cancellationToken);
                var now = await _queues.OfAsync(printer, cancellationToken);
                var finding = QueueDiagnosis.OfQueue(queues, now);
                if (finding.Outcome == TroubleOutcome.Cause || look == MostLooks || !(QueueDiagnosis.MayBePassing(now) || finding.Note == TroubleNote.StillWaiting)) return finding;
                queues = now;
            }
        }
        catch (PrintQueueException ex) when (ex.Problem == PrintQueueProblem.ServiceStopped)
        {
            return Of(TroubleCause.ServiceStopped);
        }
        catch (PrintQueueException ex)
        {
            _report(ex);
            return new(TroubleOutcome.Skipped, TroubleNote.Unread);
        }
    }

    /// <param name="changeOf">Null when the queue is no longer as it was said to the user.</param>
    private async Task<TroubleRepairResult> ChangeAsync(TroubleRepair repair, Func<SystemPrinter, Action?> changeOf, Action onDone, CancellationToken cancellationToken)
    {
        var printer = _printers.Find(repair.Id);
        var isAsked = false;
        try
        {
            var queue = (await _queues.OfAsync(printer, cancellationToken)).FirstOrDefault(q => !q.IsAstray && q.Queue.Name == repair.Queue);
            if (queue is null || changeOf(queue.Queue) is not { } change) return new(TroubleRepairOutcome.Changed);
            cancellationToken.ThrowIfCancellationRequested();
            isAsked = true;
            // Once asked, the system does it: what was done is noted even if nobody waits for it any more.
            await SystemWork.RunAsync(() =>
            {
                change();
                lock (_gate) onDone();
                return true;
            }, CancellationToken.None);
            return new(TroubleRepairOutcome.Done);
        }
        catch (PrintQueueException ex)
        {
            _report(ex);
            return new(ex.Problem switch
            {
                PrintQueueProblem.Refused => TroubleRepairOutcome.Refused,
                PrintQueueProblem.Late when isAsked => TroubleRepairOutcome.Late,
                _ => TroubleRepairOutcome.Failed,
            });
        }
    }

    private PrinterHealth HealthOf(RegisteredPrinter printer) => _printers.Current.Printers.First(card => card.Id == printer.Id.ToString()).Health;

    private static TroubleFinding Of(TroubleCause cause) => new(TroubleOutcome.Cause, Cause: cause);
}
