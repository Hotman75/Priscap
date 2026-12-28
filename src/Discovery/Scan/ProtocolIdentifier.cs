using System.Net;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Discovery.Scan;

/// <summary>Asks the protocol that goes with each port. Nothing is ever sent to the raw port: it would be printed.</summary>
public sealed class ProtocolIdentifier(ProbeOptions? options = null) : IPortIdentifier
{
    private readonly IppProbe _ipp = new(options ?? new());
    private readonly EsclProbe _escl = new(options ?? new());

    public async Task<Sighting?> IdentifyAsync(IPEndPoint endpoint, Func<Task> waitTurn, CancellationToken cancellationToken)
    {
        if (endpoint.Port is ScanPorts.Http or ScanPorts.Https) await waitTurn();
        var host = endpoint.Address.ToString();
        var result = endpoint.Port switch
        {
            ScanPorts.Raw => new ProbeResult(new(ServiceType.RawPort, ScanPorts.Raw, null, DiscoveredService.NoText)),
            ScanPorts.Http => await _escl.ReadAsync(host, ScanPorts.Http, isSecure: false, cancellationToken),
            ScanPorts.Https => await _escl.ReadAsync(host, ScanPorts.Https, isSecure: true, cancellationToken),
            ScanPorts.Ipp => await ReadIppAsync(host, ScanPorts.Ipp, waitTurn, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
        return result.Service is null ? null : new Sighting(result.Service, [endpoint.Address])
        {
            Name = result.Name,
            Model = result.Model,
            Uuid = result.Uuid,
            SerialNumber = result.SerialNumber,
        };
    }

    /// <summary>Some printers only speak over TLS there.</summary>
    internal async Task<ProbeResult> ReadIppAsync(string host, int port, Func<Task> waitTurn, CancellationToken cancellationToken)
    {
        var plain = await _ipp.ReadAsync(host, port, isSecure: false, path: null, cancellationToken, waitTurn);
        return plain.Service is not null ? plain : await _ipp.ReadAsync(host, port, isSecure: true, path: null, cancellationToken, waitTurn);
    }
}
