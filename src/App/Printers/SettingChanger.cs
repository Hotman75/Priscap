using System.Collections.Concurrent;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Hp;
using PrinterApp.Devices.Settings;
using PrinterApp.Devices.Writing;

namespace PrinterApp.App.Printers;

/// <summary>Changes one setting of a printer, and says what the printer was at once it was read again.</summary>
/// <param name="note">Told of what is sent to the printer.</param>
internal sealed class SettingChanger(PrinterMonitor monitor, SentLog log, TimeProvider clock, Action<string> note)
{
    /// <summary>Two values asked for in a row are sent one after the other, so that each one is checked.</summary>
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _turns = new();

    /// <exception cref="BridgeException">It did not answer: nothing was sent.</exception>
    public async Task<SettingChange> SleepAfterAsync(Guid id, int minutes, CancellationToken cancellationToken)
    {
        var (outcome, before, now) = await ChangeAsync(id, HpSleepPage.Setting, minutes, cancellationToken);
        return new(ResultOf(outcome), before, now);
    }

    /// <exception cref="BridgeException">It did not answer: nothing was sent.</exception>
    public async Task<KeySoundChange> KeySoundAtAsync(Guid id, KeySoundLevel level, CancellationToken cancellationToken)
    {
        var (outcome, before, now) = await ChangeAsync(id, HpKeySoundPage.Setting, Enum.Parse<SoundLevel>(level.ToString()), cancellationToken);
        return new(ResultOf(outcome), before?.ToLevel(), now?.ToLevel());
    }

    /// <exception cref="BridgeException">It did not answer: nothing was sent.</exception>
    public async Task<ScreenLanguageChange> ScreenLanguageToAsync(Guid id, string language, CancellationToken cancellationToken)
    {
        if (LanguageCode.Read(language) is not { } code) return new(SettingChangeResult.NotOffered, null, null);
        var (outcome, before, now) = await ChangeAsync(id, HpLanguagePage.Setting, code, cancellationToken);
        return new(ResultOf(outcome), before?.ToString(), now?.ToString());
    }

    /// <summary>Who no longer waits for the result does not stop the work: what was sent is always checked.</summary>
    private Task<HpSettingChanged<T>> ChangeAsync<T>(Guid id, HpChangeable<T> setting, T value, CancellationToken cancellationToken) where T : struct =>
        Task.Run(() => WorkAsync(id, setting, value), CancellationToken.None).WaitAsync(cancellationToken);

    private async Task<HpSettingChanged<T>> WorkAsync<T>(Guid id, HpChangeable<T> setting, T value) where T : struct
    {
        var turn = _turns.GetOrAdd(id, _ => new(1, 1));
        await turn.WaitAsync();
        try
        {
            var printer = await monitor.ConfirmAsync(id, CancellationToken.None) ?? throw new BridgeException(BridgeErrorCodes.NoAnswer);
            var change = new HpSettingChange(printer.Hosts.First(), printer.Identity.Model, printer.Services);
            return await change.ToAsync(setting, value, note, new SentAttempt(log, id, clock).Note, CancellationToken.None);
        }
        finally
        {
            turn.Release();
        }
    }

    private static SettingChangeResult ResultOf(WriteOutcome outcome) => outcome switch
    {
        WriteOutcome.Done => SettingChangeResult.Changed,
        WriteOutcome.DoneWithOtherChanges => SettingChangeResult.ChangedWithOthers,
        WriteOutcome.NotTaken => SettingChangeResult.NotTaken,
        WriteOutcome.NotOffered => SettingChangeResult.NotOffered,
        WriteOutcome.Unverified => SettingChangeResult.Unverified,
        _ => throw new BridgeException(BridgeErrorCodes.NoAnswer),
    };
}
