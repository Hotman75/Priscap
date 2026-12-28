namespace PrinterApp.Discovery;

/// <summary>From the most useful to know a printer to the least.</summary>
public enum ServiceType
{
    Ipp,
    Ipps,
    Escl,
    EsclSecure,

    /// <summary>The port that prints whatever it receives, usually 9100.</summary>
    RawPort,
}
