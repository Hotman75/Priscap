namespace PrinterApp.Discovery.Scan;

/// <summary>The only ports a scan may ever touch.</summary>
public static class ScanPorts
{
    public const int Ipp = 631, Raw = 9100, Http = 80, Https = 443;

    /// <summary>Those that reveal a printer.</summary>
    public static IReadOnlyList<int> Printing { get; } = [Ipp, Raw];

    /// <summary>Tried only on a host where a printing port is open, to know it better.</summary>
    public static IReadOnlyList<int> Confirming { get; } = [Http, Https];
}
