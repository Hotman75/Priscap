using PrinterApp.Devices.Status;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Devices.Hp;

/// <summary>Asks an HP printer why it stopped, when the standard protocols do not tell. Only reads.</summary>
/// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
public sealed class HpStopReader(string host, string? model, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null)
{
    private readonly HpAlertsReader _alerts = new(host, model, services, options);
    private readonly HpInkConfirmation _ink = new(host, model, services, options);

    /// <summary>Fails only when cancelled before the reason is known.</summary>
    internal async Task<PrinterStatus> ExplainAsync(PrinterStatus status, CancellationToken cancellationToken)
    {
        var explained = HpStop.Explain(status, await _alerts.ReadStateAsync(cancellationToken));
        if (!explained.Conditions.Any(IsToConfirm)) return explained;
        try
        {
            if (!await _ink.IsOfferedAsync(cancellationToken)) return explained;
        }
        catch (OperationCanceledException)
        {
            // The reason is known: only the button is missing.
            return explained;
        }
        return explained with { Conditions = [.. explained.Conditions.Select(c => IsToConfirm(c) ? c with { CanContinue = true } : c)] };
    }

    private static bool IsToConfirm(Condition condition) => condition.Kind == ConditionKind.SupplyToConfirm;
}
