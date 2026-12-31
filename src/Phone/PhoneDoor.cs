namespace PrinterApp.Phone;

/// <summary>An address where a program may answer the local network without administrator rights.</summary>
/// <param name="Host">As it was reserved: "*" and "+" are not the same reservation.</param>
/// <param name="Folder">Starts and ends with a slash.</param>
public sealed record PhoneDoor(string Host, int Port, string Folder);
