namespace PrinterApp.Discovery.Probing;

/// <summary>Why an address could not be read, or not completely. From the least to the most telling.</summary>
public enum DiscoveryError
{
    NoAnswer,
    NameNotFound,

    /// <summary>Something answers, but it neither prints nor scans in a known way.</summary>
    NotAPrinter,

    /// <summary>A device answers with a certificate that nobody accepted yet.</summary>
    CertificateRefused,
}
