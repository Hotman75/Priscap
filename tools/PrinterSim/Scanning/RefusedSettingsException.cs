namespace PrinterApp.PrinterSim.Scanning;

/// <summary>The scanner cannot scan with these settings.</summary>
internal sealed class RefusedSettingsException(string message) : Exception(message);
