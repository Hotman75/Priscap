using System.Net;

namespace PrinterApp.Ipp.Client;

/// <summary>The exchange failed before the printer could give an IPP status.</summary>
public sealed class IppTransportException(IppTransportError error, Exception? inner = null)
    : Exception($"IPP exchange failed: {error}.", inner)
{
    public IppTransportError Error { get; } = error;

    /// <summary>Set for <see cref="IppTransportError.HttpStatus"/> and <see cref="IppTransportError.Redirected"/>.</summary>
    public HttpStatusCode? HttpStatus { get; init; }

    /// <summary>Set for <see cref="IppTransportError.CertificateRefused"/>.</summary>
    public DeviceCertificate? Certificate { get; init; }
}
