using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Devices.Capabilities;

/// <summary>Chooses how to ask a device, from the services it offers.</summary>
public static class CapabilitySources
{
    private const string UsualIppPath = "ipp/print", UsualEsclPath = "eSCL";

    /// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
    /// <returns>One source per protocol. The encrypted service only serves when there is no other.</returns>
    public static IReadOnlyList<ICapabilitySource> For(string host, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null)
    {
        var probe = options ?? new();
        var sources = new List<ICapabilitySource>();
        if (First(services, ServiceType.Ipp, ServiceType.Ipps) is { } printer
            && Address(printer.Type == ServiceType.Ipps ? "ipps" : "ipp", host, printer, UsualIppPath) is { } printerAddress)
            sources.Add(new IppCapabilitySource(
                printerAddress,
                new() { ConnectTimeout = probe.ConnectTimeout, AnswerTimeout = probe.AnswerTimeout, AcceptCertificate = probe.AcceptCertificate }));
        if (First(services, ServiceType.Escl, ServiceType.EsclSecure) is { } scanner
            && Address(scanner.Type == ServiceType.EsclSecure ? "https" : "http", host, scanner, UsualEsclPath) is { } scannerAddress)
            sources.Add(new EsclCapabilitySource(scannerAddress, probe));
        return sources;
    }

    private static DiscoveredService? First(IReadOnlyList<DiscoveredService> services, ServiceType clear, ServiceType secure) =>
        services.FirstOrDefault(s => s.Type == clear) ?? services.FirstOrDefault(s => s.Type == secure);

    /// <returns>Null when the network or the file gave a name that cannot be one.</returns>
    private static Uri? Address(string scheme, string host, DiscoveredService service, string usualPath) =>
        Uri.TryCreate($"{scheme}://{host}:{service.Port}/{service.Path ?? usualPath}", UriKind.Absolute, out var address) ? address : null;
}
