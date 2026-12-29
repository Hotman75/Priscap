using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Devices.Hp;

/// <summary>Asks an HP printer for its own alerts: they tell more than the standard protocols do. Only reads.</summary>
/// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
public sealed class HpAlertsReader(string host, string? model, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null)
{
    private const string Page = "/DevMgmt/ProductStatusDyn.xml";

    /// <summary>Fails only when cancelled. Empty when the printer says nothing, or is not from HP.</summary>
    public Task<IReadOnlyList<string>> ReadAsync(CancellationToken cancellationToken) => ReadAsync(HpAlertsPage.Read, cancellationToken);

    /// <summary>Only the state of the printer as a whole.</summary>
    /// <inheritdoc cref="ReadAsync(CancellationToken)"/>
    public Task<IReadOnlyList<string>> ReadStateAsync(CancellationToken cancellationToken) => ReadAsync(HpAlertsPage.ReadState, cancellationToken);

    private async Task<IReadOnlyList<string>> ReadAsync(Func<ReadOnlyMemory<byte>, IReadOnlyList<string>> read, CancellationToken cancellationToken) =>
        HpPageReader.IsHp(model) && (await new HpPageReader(host, services, options ?? new()).ReadAsync(Page, cancellationToken)).Page is { } page
            ? read(page) : [];
}
