namespace PrinterApp.Bridge.Contract;

/// <summary>What to ask for in a shop.</summary>
/// <param name="ToBuy">The cartridges that are almost empty or empty, without those that a subscription sends.</param>
/// <param name="HasAnswered">Otherwise a missing reference may only be one that could not be read.</param>
public sealed record SupplyReferences(IReadOnlyList<SupplyToBuy> ToBuy, bool HasAnswered);

/// <param name="Reference">Null when neither the printer nor the user gave it.</param>
public sealed record SupplyToBuy(PrinterSupply Supply, string? Reference);

/// <summary>What to ask for in a shop for each cartridge, whatever is left in it.</summary>
/// <param name="Drums">Sold apart from the toner, for the laser printers that have them so.</param>
/// <param name="HasAnswered">Otherwise a missing reference may only be one that could not be read.</param>
/// <param name="Site">Where the maker helps to find a reference. Null when no page of this maker is known.</param>
public sealed record BuyingGuide(IReadOnlyList<SupplyChoice> Cartridges, IReadOnlyList<SupplyChoice> Drums, bool HasAnswered, MakerSite? Site);

/// <param name="Key">Names the supply when the user writes its reference down.</param>
/// <param name="Reference">Null when neither the printer nor the user gave it.</param>
/// <param name="NotedAt">When the user wrote it down, in milliseconds. Null when the printer gives it.</param>
/// <param name="IsSubscribed">The maker sends the next one: there is nothing to buy.</param>
public sealed record SupplyChoice(PrinterSupply Supply, string Key, string? Reference, long? NotedAt, bool IsSubscribed);

/// <param name="Model">As it is searched there, without the name of the maker.</param>
public sealed record MakerSite(string Maker, string Model);

public sealed record ReferencesNoted(string Id, IReadOnlyList<ReferenceNoted> References);

/// <param name="Key">The one of <see cref="SupplyChoice"/>.</param>
/// <param name="Reference">Null, or blank, to forget it.</param>
public sealed record ReferenceNoted(string Key, string? Reference);
