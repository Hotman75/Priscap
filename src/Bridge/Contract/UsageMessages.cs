namespace PrinterApp.Bridge.Contract;

/// <summary>An ink printer that has not printed for long.</summary>
/// <param name="Days">At least that many.</param>
/// <param name="IsRead">The user was told.</param>
public sealed record PrinterPause(int Days, bool IsRead);

/// <param name="Cartridges">Empty when the printer does not say where its ink goes.</param>
public sealed record InkUse(IReadOnlyList<CartridgeUse> Cartridges);

/// <param name="Colors">As #RRGGBB; empty when they are not known.</param>
/// <param name="UpkeepPercent">The share of the drops that went to cleaning, from the counters of the printer.</param>
public sealed record CartridgeUse(IReadOnlyList<string> Colors, int UpkeepPercent);
