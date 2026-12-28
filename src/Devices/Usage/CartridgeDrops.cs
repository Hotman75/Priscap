namespace PrinterApp.Devices.Usage;

/// <summary>The drops that left the cartridges of one color since the printer was made. They only grow.</summary>
/// <param name="Colors">As #RRGGBB; empty when the name of the color is not known.</param>
/// <param name="Upkeep">Those used to look after the print head, counted in <paramref name="Total"/> too.</param>
/// <param name="LowInk">Changes when the printer notices that the cartridge is almost empty. Null when it does not say.</param>
/// <param name="Cartridges">How many were put in. Null when it does not say.</param>
public sealed record CartridgeDrops(IReadOnlyList<string> Colors, long Total, long Upkeep, long? LowInk, long? Cartridges);
