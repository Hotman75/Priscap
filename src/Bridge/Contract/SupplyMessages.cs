namespace PrinterApp.Bridge.Contract;

/// <summary>What to ask for in a shop.</summary>
/// <param name="ToBuy">The cartridges that are almost empty or empty, without those that a subscription sends.</param>
/// <param name="HasAnswered">Otherwise a missing reference may only be one that could not be read.</param>
public sealed record SupplyReferences(IReadOnlyList<SupplyToBuy> ToBuy, bool HasAnswered);

/// <param name="Reference">Null when the printer does not give it.</param>
public sealed record SupplyToBuy(PrinterSupply Supply, string? Reference);
