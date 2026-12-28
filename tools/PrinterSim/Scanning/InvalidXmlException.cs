namespace PrinterApp.PrinterSim.Scanning;

/// <summary>The body of the request is not the XML that was expected.</summary>
internal sealed class InvalidXmlException(string message) : Exception(message);
