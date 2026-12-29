namespace PrinterApp.Bridge.Contract;

/// <summary>What the pages of a printer cost in ink or toner.</summary>
/// <param name="Currency">The one of this computer, as three letters, for the prices to come.</param>
/// <param name="CountsPages">False when the printer does not tell how many pages it has printed: nothing can be measured.</param>
/// <param name="Cartridges">Empty when the printer does not measure what is left in them.</param>
public sealed record PageCosts(string Currency, bool CountsPages, IReadOnlyList<CartridgeCost> Cartridges);

/// <param name="Cartridge">Names it in <see cref="CartridgePricing"/>.</param>
/// <param name="Name">The one the printer gives; it may be empty.</param>
/// <param name="Colors">As #RRGGBB.</param>
/// <param name="Pages">That a full one prints, cleanings included, as measured on this printer. Null when it is not known yet.</param>
public sealed record CartridgeCost(string Cartridge, string Name, PrinterSupplyKind Kind, IReadOnlyList<string> Colors, int? Pages, CartridgePrice? Price);

/// <param name="Currency">The one of the computer when the price was typed.</param>
public sealed record CartridgePrice(double Amount, string Currency);

/// <param name="Id">The printer.</param>
/// <param name="Amount">Null to forget the price.</param>
public sealed record CartridgePricing(string Id, string Cartridge, double? Amount);
