using System.Collections.Concurrent;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Hp;

namespace PrinterApp.App.Printers;

/// <summary>Makes a printer that waits for a "Continue" go on, and only says so once the printer does.</summary>
/// <param name="note">Told of what is sent to the printer.</param>
internal sealed class PrinterResumer(PrinterMonitor monitor, SentLog log, TimeProvider clock, Action<string> note)
{
    /// <summary>The first reading may have begun before the change, and the printer takes a moment.</summary>
    private const int Readings = 6;

    private static readonly TimeSpan BetweenReadings = TimeSpan.FromSeconds(1);

    private readonly ConcurrentDictionary<Guid, Lazy<Task>> _running = new();

    /// <summary>
    /// A second click joins the first one: nothing is sent twice. Who no longer waits for the result does not stop
    /// the work either, so that what was sent is always checked; each step has its own limit of time.
    /// </summary>
    /// <exception cref="BridgeException">It did not answer, or it still waits.</exception>
    public Task RunAsync(Guid id, CancellationToken cancellationToken) =>
        _running.GetOrAdd(id, _ => new(() => Task.Run(() => WorkAsync(id), CancellationToken.None))).Value.WaitAsync(cancellationToken);

    private async Task WorkAsync(Guid id)
    {
        try
        {
            var printer = await monitor.ConfirmAsync(id, CancellationToken.None) ?? throw new BridgeException(BridgeErrorCodes.NoAnswer);
            var sent = new SentAttempt(log, id, clock);
            var ink = new HpInkConfirmation(printer.Hosts.First(), printer.Identity.Model, printer.Services);
            if (!await ink.ContinueAsync(note, sent.Note, CancellationToken.None)) throw new BridgeException(BridgeErrorCodes.NoAnswer);
            for (var i = 0; i < Readings; i++)
            {
                if (i > 0) await Task.Delay(BetweenReadings);
                await monitor.RefreshAsync(id);
                if (!HasGoneOn(monitor.HealthOf(id))) continue;
                sent.Conclude(hasGoneOn: true);
                return;
            }
            var isStopped = monitor.HealthOf(id).State == HealthState.Stopped;
            sent.Conclude(isStopped ? false : null);
            throw new BridgeException(isStopped ? BridgeErrorCodes.CannotContinue : BridgeErrorCodes.NoAnswer);
        }
        finally
        {
            _running.TryRemove(id, out _);
        }
    }

    /// <summary>Only what the printer says counts: silence, or a stop without a reason, proves nothing. Another reason to stop is told by itself.</summary>
    private static bool HasGoneOn(PrinterHealth health) => health.State switch
    {
        HealthState.Ready or HealthState.Busy => true,
        HealthState.Stopped => health.Causes.Any(c => c.Severity == HealthSeverity.Blocking)
            && health.Causes.All(c => c.Severity != HealthSeverity.Blocking || c.Kind is not (HealthCauseKind.SupplyToConfirm or HealthCauseKind.Other)),
        _ => false,
    };
}
