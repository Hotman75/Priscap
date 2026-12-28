namespace PrinterApp.Snmp;

/// <summary>The device gave no usable answer.</summary>
public sealed class SnmpException(string message, Exception? inner = null) : Exception(message, inner);
