using PrinterApp.Devices.Writing;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Devices.Hp;

/// <summary>Changes the delay before an HP printer goes to sleep, on the models where this was checked.</summary>
/// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
internal sealed class HpSleepChange(string host, string? model, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null)
{
    private readonly ProbeOptions _options = options ?? new();

    /// <summary>Only reads. Empty when the delay cannot be changed; null when the printer did not say.</summary>
    public async Task<IReadOnlyList<int>?> ChoicesAsync(CancellationToken cancellationToken)
    {
        if (!HpSleepPage.IsProvenOn(model)) return [];
        var answer = await Reader().ReadAsync(HpSleepPage.CapabilitiesPath, cancellationToken);
        return answer.Page is { } page ? HpSleepPage.Choices(page) : answer.HasAnswered ? [] : null;
    }

    /// <param name="minutes">Refused unless the printer itself allows it.</param>
    /// <param name="note">Told of each write.</param>
    /// <param name="sent">Told of the write that leaves, then of what came of it.</param>
    public async Task<SleepChanged> ToAsync(int minutes, Action<string> note, Action<PrinterWrite, WriteOutcome> sent, CancellationToken cancellationToken)
    {
        if (!HpSleepPage.IsProvenOn(model)) return new(WriteOutcome.NotOffered, null, null);
        if (await ChoicesAsync(cancellationToken) is not { } choices) return new(WriteOutcome.NoAnswer, null, null);
        var answer = await Reader().ReadAsync(HpSleepPage.Path, cancellationToken);
        if (answer.Page is not { } page) return new(WriteOutcome.NoAnswer, null, null);
        var before = HpSleepPage.MinutesOf(page);
        // Changed meanwhile on the printer itself: there is nothing left to send.
        if (before == minutes) return new(WriteOutcome.Done, before, before);
        if (!choices.Contains(minutes)) return new(WriteOutcome.NotOffered, before, before);
        var outcome = await new PrinterWriter(host, services, _options, note, sent).SendAsync(PrinterWrite.SleepAfter(minutes), cancellationToken);
        return new(outcome, before, outcome switch
        {
            WriteOutcome.Done or WriteOutcome.DoneWithOtherChanges => minutes,
            // It may be at a third value, set on the printer itself.
            WriteOutcome.NotTaken => await NowAsync(),
            _ => null,
        });
    }

    private async Task<int?> NowAsync() =>
        (await Reader().ReadAsync(HpSleepPage.Path, CancellationToken.None)).Page is { } page ? HpSleepPage.MinutesOf(page) : null;

    private HpPageReader Reader() => new(host, services, _options);
}

/// <param name="Before">In minutes, read just before anything was sent; null when it is not known.</param>
/// <param name="Now">In minutes, as read on the printer afterwards; null when it is not known.</param>
internal sealed record SleepChanged(WriteOutcome Outcome, int? Before, int? Now);
