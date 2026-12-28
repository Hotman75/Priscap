namespace PrinterApp.Devices.Finding;

/// <summary>From the least to the most that was learned.</summary>
public enum FindStatus
{
    NotFound,

    /// <summary>Another device answers at its last address, and it was seen nowhere else.</summary>
    AnotherDevice,

    /// <summary>Something answers that may be this printer, but nothing proves it: the user decides.</summary>
    Unconfirmed,

    /// <summary>Something answers with a certificate that nobody accepted yet.</summary>
    CertificateRefused,
    Found,
}
