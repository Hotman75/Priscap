using PrinterApp.Devices.Writing;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Devices.Hp;

/// <summary>Changes a setting of an HP printer, on the models where this was checked.</summary>
/// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
internal sealed class HpSettingChange(string host, string? model, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null)
{
    private readonly ProbeOptions _options = options ?? new();

    /// <summary>Only reads what the printer allows.</summary>
    /// <returns>Empty when nothing can be changed; null when the printer did not say.</returns>
    public async Task<ReadOnlyMemory<byte>?> CapabilitiesAsync(CancellationToken cancellationToken)
    {
        if (!HpConfigPage.IsProvenOn(model)) return ReadOnlyMemory<byte>.Empty;
        var answer = await Reader().ReadAsync(HpConfigPage.CapabilitiesPath, cancellationToken);
        if (answer.Page is { } page) return page;
        // Written out: in a conditional, null would become an empty page.
        if (!answer.HasAnswered) return null;
        return ReadOnlyMemory<byte>.Empty;
    }

    /// <param name="value">Refused unless the printer itself allows it.</param>
    /// <param name="note">Told of each write.</param>
    /// <param name="sent">Told of the write that leaves, then of what came of it.</param>
    public async Task<HpSettingChanged<T>> ToAsync<T>(
        HpChangeable<T> setting, T value, Action<string> note, Action<PrinterWrite, WriteOutcome> sent, CancellationToken cancellationToken) where T : struct
    {
        if (!HpConfigPage.IsProvenOn(model)) return new(WriteOutcome.NotOffered, null, null);
        if (await CapabilitiesAsync(cancellationToken) is not { } capabilities) return new(WriteOutcome.NoAnswer, null, null);
        var answer = await Reader().ReadAsync(HpConfigPage.Path, cancellationToken);
        if (answer.Page is not { } page) return new(WriteOutcome.NoAnswer, null, null);
        var before = setting.Read(page);
        // Changed meanwhile on the printer itself: there is nothing left to send.
        if (Equals(before, value)) return new(WriteOutcome.Done, before, before);
        if (!setting.Choices(capabilities).Contains(value)) return new(WriteOutcome.NotOffered, before, before);
        var outcome = await new PrinterWriter(host, services, _options, note, sent).SendAsync(setting.Write(value), cancellationToken);
        return new(outcome, before, outcome switch
        {
            WriteOutcome.Done or WriteOutcome.DoneWithOtherChanges => value,
            // It may be at a third value, set on the printer itself.
            WriteOutcome.NotTaken => await NowAsync(setting),
            _ => null,
        });
    }

    private async Task<T?> NowAsync<T>(HpChangeable<T> setting) where T : struct =>
        (await Reader().ReadAsync(HpConfigPage.Path, CancellationToken.None)).Page is { } page ? setting.Read(page) : null;

    private HpPageReader Reader() => new(host, services, _options);
}

/// <param name="Before">Read just before anything was sent; null when it is not known.</param>
/// <param name="Now">As read on the printer afterwards; null when it is not known.</param>
internal sealed record HpSettingChanged<T>(WriteOutcome Outcome, T? Before, T? Now) where T : struct;
