namespace PrinterApp.Bridge.Contract;

/// <summary>The cartridges that followed one another in a printer, told from their levels.</summary>
/// <param name="Currency">The one of this computer, as three letters, for the prices to come.</param>
/// <param name="CountsPages">False when the printer does not tell how many pages it has printed: only dates are known.</param>
/// <param name="Since">When the levels were first kept, in milliseconds since 1970. Null when they never were.</param>
/// <param name="Cartridges">Empty when the printer does not measure what is left in them.</param>
public sealed record CartridgeLog(string Currency, bool CountsPages, long? Since, IReadOnlyList<LoggedCartridge> Cartridges);

/// <param name="Cartridge">Names it in <see cref="StayPricing"/>.</param>
/// <param name="Name">The one the printer gives; it may be empty.</param>
/// <param name="Colors">As #RRGGBB.</param>
/// <param name="Stays">The one in place first. Never empty.</param>
public sealed record LoggedCartridge(string Cartridge, string Name, PrinterSupplyKind Kind, IReadOnlyList<string> Colors, IReadOnlyList<CartridgeStay> Stays);

/// <summary>One cartridge, from the day it was put in to the day another took its place.</summary>
/// <param name="Since">In milliseconds since 1970.</param>
/// <param name="Until">Null for the one in place.</param>
/// <param name="IsFirst">It was already there when the levels were first kept.</param>
/// <param name="Pages">Null when they could not be counted.</param>
/// <param name="IsAtLeast">Some of its pages were not seen.</param>
/// <param name="IsUnsure">So many pages came out while the app was closed that there may have been several cartridges.</param>
/// <param name="IsPriceCarried">The price is that of a cartridge before it: nothing was typed for this one.</param>
/// <param name="PageCost">In the currency of the price. Only for a cartridge that is finished and whose pages were all seen.</param>
public sealed record CartridgeStay(
    long Since, long? Until, bool IsFirst, long? Pages, bool IsAtLeast, bool IsUnsure, CartridgePrice? Price, bool IsPriceCarried, double? PageCost);

/// <param name="Id">The printer.</param>
/// <param name="Since">Of the stay, as it was told.</param>
/// <param name="Amount">Null to forget the price.</param>
public sealed record StayPricing(string Id, string Cartridge, long Since, double? Amount);
