namespace PrinterApp.Scanning;

/// <param name="Number">From 1, in the order of the scanner.</param>
/// <param name="Data">The file as the scanner sent it. A PDF may hold several pages.</param>
public sealed record ScannedPage(int Number, ScanFormat Format, ReadOnlyMemory<byte> Data);
