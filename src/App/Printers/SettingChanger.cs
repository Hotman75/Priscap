using System.Collections.Concurrent;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Hp;
using PrinterApp.Devices.Writing;

namespace PrinterApp.App.Printers;

/// <summary>Changes one setting of a printer, and says what the printer was at once it was read again.</summary>
/// <param name="note">Told of what is sent to the printer.</param>
internal sealed class SettingChanger(PrinterMonitor monitor, SentLog log, TimeProvider clock, Action<string> note)
{
    /// <summary>Two values asked for in a row are sent one after the other, so that each one is checked.</summary>
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _turns = new();

    /// <summary>Who no longer waits for the result does not stop the work: what was sent is always checked.</summary>
    /// <exception cref="BridgeException">It did not answer: nothing was sent.</exception>
    public Task<SettingChange> SleepAfterAsync(Guid id, int minutes, CancellationToken cancellationToken) =>
        Task.Run(() => WorkAsync(id, minutes), CancellationToken.None).WaitAsync(cancellationToken);

    private async Task<SettingChange> WorkAsync(Guid id, int minutes)
    {
        var turn = _turns.GetOrAdd(id, _ => new(1, 1));
        await turn.WaitAsync();
        try
        {
            var printer = await monitor.ConfirmAsync(id, CancellationToken.None) ?? throw new BridgeException(BridgeErrorCodes.NoAnswer);
            var change = new HpSleepChange(printer.Hosts.First(), printer.Identity.Model, printer.Services);
            var (outcome, before, now) = await change.ToAsync(minutes, note, new SentAttempt(log, id, clock).Note, CancellationToken.None);
            return new(outcome switch
            {
                WriteOutcome.Done => SettingChangeResult.Changed,
                WriteOutcome.DoneWithOtherChanges => SettingChangeResult.ChangedWithOthers,
                WriteOutcome.NotTaken => SettingChangeResult.NotTaken,
                WriteOutcome.NotOffered => SettingChangeResult.NotOffered,
                WriteOutcome.Unverified => SettingChangeResult.Unverified,
                _ => throw new BridgeException(BridgeErrorCodes.NoAnswer),
            }, before, now);
        }
        finally
        {
            turn.Release();
        }
    }
}
