using PrinterApp.Ipp.Client;

namespace PrinterApp.Discovery.Probing;

public sealed class DiscoveryException(DiscoveryError error, DeviceCertificate? certificate = null)
    : Exception($"Discovery failed: {error}.")
{
    public DiscoveryError Error { get; } = error;

    /// <summary>Set for <see cref="DiscoveryError.CertificateRefused"/>.</summary>
    public DeviceCertificate? Certificate { get; } = certificate;
}
