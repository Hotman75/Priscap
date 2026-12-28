namespace PrinterApp.PrinterSim.Documents;

/// <summary>The printer cannot print this document.</summary>
public sealed class InvalidDocumentException(string message) : Exception(message);
