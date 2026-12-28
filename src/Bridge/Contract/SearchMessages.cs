namespace PrinterApp.Bridge.Contract;

/// <param name="IsWide">Also asks each address around this computer. Only when the user wants it.</param>
public sealed record SearchRequest(bool IsWide);

public sealed record SearchProgress(bool IsRunning, bool IsWide, IReadOnlyList<FoundPrinter> Found);

/// <param name="Id">Only valid until the next search.</param>
/// <param name="IsKept">Already among the printers of the user.</param>
public sealed record FoundPrinter(string Id, string Name, bool CanPrint, bool CanScan, bool IsKept);

/// <param name="Address">As typed by the user.</param>
public sealed record TypedAddress(string Address);
