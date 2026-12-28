using PrinterApp.Ipp.Client;

namespace PrinterApp.Discovery.Probing;

/// <summary>Either a service, or the reason why there is none.</summary>
internal sealed record ProbeResult(DiscoveredService? Service, DiscoveryError Error = DiscoveryError.NoAnswer)
{
    public string? Name { get; init; }

    public string? Model { get; init; }

    public Guid? Uuid { get; init; }

    public DeviceCertificate? Certificate { get; init; }

    public static ProbeResult From(IppTransportException exception) => new(null, exception.Error switch
    {
        IppTransportError.NameNotFound => DiscoveryError.NameNotFound,
        IppTransportError.CertificateRefused => DiscoveryError.CertificateRefused,
        IppTransportError.ConnectionRefused or IppTransportError.Unreachable or IppTransportError.Timeout => DiscoveryError.NoAnswer,
        _ => DiscoveryError.NotAPrinter,
    })
    { Certificate = exception.Certificate };
}
