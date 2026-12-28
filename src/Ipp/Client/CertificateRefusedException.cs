using System.Security.Authentication;

namespace PrinterApp.Ipp.Client;

/// <summary>Stops a TLS handshake, and tells which certificate was the reason.</summary>
internal sealed class CertificateRefusedException(DeviceCertificate certificate) : AuthenticationException("The certificate was refused.")
{
    public DeviceCertificate Certificate { get; } = certificate;
}
