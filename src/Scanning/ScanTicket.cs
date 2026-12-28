namespace PrinterApp.Scanning;

/// <summary>A scan in the words of the scanner: every value is one that it announces.</summary>
/// <param name="Settings">What will really be done, which may differ from what was asked.</param>
/// <param name="ColorMode">For example "RGB24".</param>
/// <param name="Intent">For example "Document"; null to leave it to the scanner.</param>
/// <param name="Version">The version of eSCL that the scanner speaks; null when it does not tell.</param>
public sealed record ScanTicket(ScanSettings Settings, ScanFormat Format, string ColorMode, string? Intent, string? Version);
