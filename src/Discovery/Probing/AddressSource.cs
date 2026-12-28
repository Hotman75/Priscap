using System.Net;
using System.Runtime.CompilerServices;

namespace PrinterApp.Discovery.Probing;

/// <summary>
/// Asks the one address the user gave: IPP first, then eSCL. Only reads. Throws
/// <see cref="DiscoveryException"/> when no device is found there, and also, after the scanner that was
/// found, when the printer has a certificate that nobody accepted yet.
/// </summary>
public sealed class AddressSource(DeviceAddress address, ProbeOptions? options = null) : IDiscoverySource
{
    private const int IppPort = 631, HttpPort = 80, HttpsPort = 443;

    private readonly IppProbe _ipp = new(options ?? new());
    private readonly EsclProbe _escl = new(options ?? new());

    public async IAsyncEnumerable<Sighting> FindAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var addresses = await HostAddresses.ResolveAsync(address.Host, cancellationToken);
        if (addresses.Count == 0) throw new DiscoveryException(DiscoveryError.NameNotFound);
        var printer = await FirstAsync(IppAttempts(cancellationToken));
        if (printer.Service is not null) yield return Describe(printer, addresses);
        var scanner = await FirstAsync(EsclAttempts(cancellationToken));
        if (scanner.Service is not null) yield return Describe(scanner, addresses);
        var isAnyFound = printer.Service is not null || scanner.Service is not null;
        if (isAnyFound && printer.Error != DiscoveryError.CertificateRefused) yield break;

        var reason = printer.Error >= scanner.Error ? printer : scanner;
        throw new DiscoveryException(reason.Error, reason.Certificate);
    }

    private IEnumerable<Func<Task<ProbeResult>>> IppAttempts(CancellationToken cancellationToken) =>
        (address.IsSecure is { } known ? [known] : (bool[])[false, true])
            .Select(isSecure => (Func<Task<ProbeResult>>)(() => _ipp.ReadAsync(address.Host, address.Port ?? IppPort, isSecure, address.Path, cancellationToken)));

    private IEnumerable<Func<Task<ProbeResult>>> EsclAttempts(CancellationToken cancellationToken)
    {
        if (address.IsSecure != true) yield return () => _escl.ReadAsync(address.Host, address.Port ?? HttpPort, isSecure: false, cancellationToken);
        if (address.IsSecure != false) yield return () => _escl.ReadAsync(address.Host, address.Port ?? HttpsPort, isSecure: true, cancellationToken);
    }

    /// <summary>The first success, or the most telling failure.</summary>
    private static async Task<ProbeResult> FirstAsync(IEnumerable<Func<Task<ProbeResult>>> attempts)
    {
        var best = new ProbeResult(null);
        foreach (var attempt in attempts)
        {
            var result = await attempt();
            if (result.Service is not null) return result;
            if (result.Error > best.Error) best = result;
        }
        return best;
    }

    private Sighting Describe(ProbeResult result, IReadOnlyList<IPAddress> addresses) => new(result.Service!, addresses)
    {
        HostName = IPAddress.TryParse(address.Host, out _) ? null : address.Host,
        Name = result.Name,
        Model = result.Model,
        Uuid = result.Uuid,
        SerialNumber = result.SerialNumber,
    };
}
