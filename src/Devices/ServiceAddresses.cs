using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Devices;

/// <summary>Where to ask a device, from the services it offers. The encrypted service only serves when there is no other.</summary>
internal static class ServiceAddresses
{
    private const string UsualIppPath = "ipp/print", UsualEsclPath = "eSCL";

    /// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
    /// <returns>Null when there is no such service.</returns>
    public static Uri? Ipp(string host, IReadOnlyList<DiscoveredService> services) =>
        First(services, ServiceType.Ipp, ServiceType.Ipps) is { } printer
            ? Address(printer.Type == ServiceType.Ipps ? "ipps" : "ipp", host, printer, UsualIppPath) : null;

    /// <inheritdoc cref="Ipp"/>
    public static Uri? Escl(string host, IReadOnlyList<DiscoveredService> services) =>
        First(services, ServiceType.Escl, ServiceType.EsclSecure) is { } scanner
            ? Address(scanner.Type == ServiceType.EsclSecure ? "https" : "http", host, scanner, UsualEsclPath) : null;

    public static IppClientOptions IppOptions(ProbeOptions options) =>
        new() { ConnectTimeout = options.ConnectTimeout, AnswerTimeout = options.AnswerTimeout, AcceptCertificate = options.AcceptCertificate };

    private static DiscoveredService? First(IReadOnlyList<DiscoveredService> services, ServiceType clear, ServiceType secure) =>
        services.FirstOrDefault(s => s.Type == clear) ?? services.FirstOrDefault(s => s.Type == secure);

    /// <returns>Null when the network or the file gave a name that cannot be one.</returns>
    private static Uri? Address(string scheme, string host, DiscoveredService service, string usualPath) =>
        Uri.TryCreate($"{scheme}://{host}:{service.Port}/{service.Path ?? usualPath}", UriKind.Absolute, out var address) ? address : null;
}
