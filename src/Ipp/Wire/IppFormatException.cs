namespace PrinterApp.Ipp.Wire;

/// <summary>The bytes are not a valid IPP message.</summary>
public sealed class IppFormatException(string message) : Exception(message);
