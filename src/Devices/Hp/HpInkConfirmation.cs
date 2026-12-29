using PrinterApp.Devices.Writing;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Devices.Hp;

/// <summary>Answers for the user when an HP printer waits, stopped, to know whether it may go on with a cartridge that is almost empty.</summary>
/// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
internal sealed class HpInkConfirmation(string host, string? model, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null)
{
    private readonly ProbeOptions _options = options ?? new();

    /// <summary>Only reads. False when it cannot be known.</summary>
    public async Task<bool> IsOfferedAsync(CancellationToken cancellationToken) => (await ReadAsync(cancellationToken)).Waiting.Count > 0;

    /// <param name="note">Told of each write.</param>
    /// <param name="sent">Told of each write that leaves, then of what came of it.</param>
    /// <returns>False when the printer did not answer; true does not mean that it goes on.</returns>
    public async Task<bool> ContinueAsync(Action<string> note, Action<PrinterWrite, WriteOutcome> sent, CancellationToken cancellationToken)
    {
        var (hasAnswered, waiting) = await ReadAsync(cancellationToken);
        var writer = new PrinterWriter(host, services, _options, note, sent);
        foreach (var label in waiting) await writer.SendAsync(PrinterWrite.ContinueWithCartridge(label), cancellationToken);
        return hasAnswered;
    }

    private async Task<(bool HasAnswered, IReadOnlyList<string> Waiting)> ReadAsync(CancellationToken cancellationToken)
    {
        if (!HpPageReader.IsHp(model)) return (true, []);
        var answer = await new HpPageReader(host, services, _options).ReadAsync(HpCartridgesPage.Path, cancellationToken);
        return answer.Page is { } page ? (true, HpCartridgesPage.Waiting(page)) : (answer.HasAnswered, []);
    }
}
