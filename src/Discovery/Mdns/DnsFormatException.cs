namespace PrinterApp.Discovery.Mdns;

/// <summary>The bytes are not a valid DNS message.</summary>
public sealed class DnsFormatException(string message) : Exception(message);
