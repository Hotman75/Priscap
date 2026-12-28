using System.Net;
using PrinterApp.Devices.Identity;
using PrinterApp.Devices.Registry;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Devices.Finding;

/// <summary>
/// Finds a kept printer again: at its last address first, then among the devices that announce
/// themselves. An address alone never proves anything. No address range is scanned.
/// </summary>
/// <param name="probe">Asks one address who is there.</param>
/// <param name="network">Listens to the announcements; each source ends by itself.</param>
/// <param name="report">Told why a source of announcements failed.</param>
public sealed class PrinterFinder(
    Func<DeviceAddress, IDiscoverySource> probe, IReadOnlyList<IDiscoverySource> network, IMacAddressReader? macAddresses = null,
    Action<IDiscoverySource, Exception>? report = null)
{
    /// <summary>Asks only at its last address: quick, for a printer that was there a moment ago.</summary>
    public async Task<FindResult> CheckAsync(RegisteredPrinter printer, CancellationToken cancellationToken = default) =>
        printer.Hosts.FirstOrDefault() is { } host
            ? await AskAsync(printer, host, printer.Services, cancellationToken) with { IsAtFirstHost = true }
            : new(FindStatus.NotFound);

    /// <summary>Asks everywhere it was seen, then listens for it.</summary>
    public async Task<FindResult> FindAsync(RegisteredPrinter printer, CancellationToken cancellationToken = default)
    {
        var best = new FindResult(FindStatus.NotFound);
        var first = printer.Hosts.FirstOrDefault();
        foreach (var host in printer.Hosts)
        {
            best = Better(best, await AskAsync(printer, host, printer.Services, cancellationToken) with { IsAtFirstHost = host == first });
            if (best.Status == FindStatus.Found) return best;
        }
        var heard = await ListenAsync(printer, cancellationToken);
        // What may be this printer, where it is expected, matters more than what may be it elsewhere.
        return heard.Status != FindStatus.Found && best.Status >= FindStatus.Unconfirmed ? best : Better(best, heard);
    }

    /// <summary>Reads who answers at an address. To use also before keeping a new printer.</summary>
    public async Task<DeviceIdentity> IdentifyAsync(DiscoveredDevice device, CancellationToken cancellationToken = default)
    {
        if (macAddresses is null) return DeviceIdentity.Of(device);
        foreach (var address in device.Addresses)
            if (await macAddresses.ReadAsync(address, cancellationToken) is { } mac) return DeviceIdentity.Of(device, mac);
        return DeviceIdentity.Of(device);
    }

    private static FindResult Better(FindResult current, FindResult next) => next.Status > current.Status ? next : current;

    /// <summary>One address for the printer and one for the scanner. The encrypted service comes first only when there is no other.</summary>
    private static IEnumerable<DeviceAddress> Places(string host, IReadOnlyList<DiscoveredService> services)
    {
        if (First(services, ServiceType.Ipp, ServiceType.Ipps) is { } printer) yield return new(host, printer.Port, printer.Path, printer.Type == ServiceType.Ipps);
        if (First(services, ServiceType.Escl, ServiceType.EsclSecure) is { } scanner) yield return new(host, scanner.Port, IsSecure: scanner.Type == ServiceType.EsclSecure);
    }

    /// <summary>The encrypted services next to a clear one, which may have been turned off since.</summary>
    private static IEnumerable<DeviceAddress> SparePlaces(string host, IReadOnlyList<DiscoveredService> services) => services
        .Where(s => (s.Type == ServiceType.Ipps && services.Any(c => c.Type == ServiceType.Ipp)) || (s.Type == ServiceType.EsclSecure && services.Any(c => c.Type == ServiceType.Escl)))
        .DistinctBy(s => s.Type)
        .Select(s => new DeviceAddress(host, s.Port, s.Type == ServiceType.Ipps ? s.Path : null, IsSecure: true));

    private static DiscoveredService? First(IReadOnlyList<DiscoveredService> services, ServiceType clear, ServiceType secure) =>
        services.FirstOrDefault(s => s.Type == clear) ?? services.FirstOrDefault(s => s.Type == secure);

    private async Task<FindResult> AskAsync(RegisteredPrinter wanted, string host, IReadOnlyList<DiscoveredService> services, CancellationToken cancellationToken)
    {
        DeviceCertificate? refused = null;
        var isRefused = false;
        var isSpareRefused = false;
        var spares = SparePlaces(host, services).Select(probe).ToList();
        // Asked together: each protocol may know something that the other does not tell.
        var session = new DiscoverySession([.. Places(host, services).Select(probe), .. spares], (source, ex) =>
        {
            if (ex is not DiscoveryException { Error: DiscoveryError.CertificateRefused } refusal) return;
            if (spares.Contains(source)) isSpareRefused = true;
            else isRefused = true;
            refused ??= refusal.Certificate;
        });
        IReadOnlyList<DiscoveredDevice> devices = [];
        await foreach (var list in session.RunAsync(cancellationToken)) devices = list;

        var best = new FindResult(FindStatus.NotFound);
        foreach (var device in devices) best = Better(best, await RecognizeAsync(wanted, device, cancellationToken));
        // A device that answers in clear needs nobody to accept its certificate, and one that is known to be another stays another.
        var isCertificateInTheWay = isRefused || (isSpareRefused && devices.Count == 0);
        return isCertificateInTheWay && best.Status != FindStatus.AnotherDevice
            ? Better(best, new(FindStatus.CertificateRefused) { Certificate = refused })
            : best;
    }

    private async Task<FindResult> RecognizeAsync(RegisteredPrinter wanted, DiscoveredDevice device, CancellationToken cancellationToken)
    {
        var identity = await IdentifyAsync(device, cancellationToken);
        return wanted.Identity.Compare(identity) switch
        {
            IdentityMatch.Same => new(FindStatus.Found, device, identity),
            IdentityMatch.Unknown when !IsAnotherModel(wanted, device) => new(FindStatus.Unconfirmed, device, identity),
            _ => new(FindStatus.AnotherDevice, device, identity),
        };
    }

    /// <summary>Some devices give one model name as a printer and another as a scanner: only the same role can be compared.</summary>
    private static bool IsAnotherModel(RegisteredPrinter wanted, DiscoveredDevice device) =>
        wanted.Identity.Model is not null && device.Model is not null && !wanted.Identity.HasSameModel(DeviceIdentity.Of(device))
        && IsPrinter(wanted.Services) == IsPrinter(device.Services);

    private static bool IsPrinter(IReadOnlyList<DiscoveredService> services) => First(services, ServiceType.Ipp, ServiceType.Ipps) is not null;

    /// <summary>An announcement is only a hint: whoever makes it is asked before it is believed.</summary>
    private async Task<FindResult> ListenAsync(RegisteredPrinter wanted, CancellationToken cancellationToken)
    {
        var best = new FindResult(FindStatus.NotFound);
        var asked = new HashSet<(IPAddress, int)>();
        await foreach (var devices in new DiscoverySession(network, report).RunAsync(cancellationToken))
        {
            foreach (var device in devices.Where(d => d.Addresses.Count > 0))
            {
                var match = wanted.Identity.Compare(DeviceIdentity.Of(device));
                if (match == IdentityMatch.Different || (match == IdentityMatch.Unknown && IsAnotherModel(wanted, device))) continue;
                var address = device.Addresses[0];
                // The list comes again each time it grows: only what is new in it is asked.
                if (!device.Services.Aggregate(false, (isNew, service) => asked.Add((address, service.Port)) || isNew)) continue;
                best = Better(best, await AskAsync(wanted, RegisteredPrinter.UrlHost(address), device.Services, cancellationToken));
                if (best.Status == FindStatus.Found) return best;
            }
        }
        // Another device elsewhere on the network says nothing about this one.
        return best.Status == FindStatus.AnotherDevice ? new(FindStatus.NotFound) : best;
    }
}
