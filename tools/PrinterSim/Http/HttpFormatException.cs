namespace PrinterApp.PrinterSim.Http;

/// <summary>The bytes are not a valid HTTP request.</summary>
internal sealed class HttpFormatException(string message) : Exception(message);
