namespace PrinterApp.Ipp.Client;

/// <summary>Why no usable IPP answer was received.</summary>
public enum IppTransportError
{
    NameNotFound,
    ConnectionRefused,
    Unreachable,
    ConnectionLost,
    Timeout,
    CertificateRefused,
    SecureConnectionFailed,
    Redirected,
    HttpStatus,
    InvalidResponse,
    ResponseTooLarge,
    WrongRequestId,
}
