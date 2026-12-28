namespace PrinterApp.Bridge.Contract;

public sealed record PrinterReference(string Id);

/// <param name="SelectedId">Null when there is no printer.</param>
public sealed record PrinterList(IReadOnlyList<PrinterCard> Printers, string? SelectedId);

/// <summary>A printer the user keeps, with what is known of it now.</summary>
/// <param name="Address">Where it was last, to be shown only.</param>
/// <param name="PictureUrl">Internal address of the picture given by the printer itself.</param>
public sealed record PrinterCard(
    string Id, string Name, string? Model, string? Address, IReadOnlyList<PrinterAbility> Abilities, string? PictureUrl, PrinterHealth Health);

public enum PrinterAbility { Print, Color, TwoSided, Borderless, Scan, Feeder, FeederTwoSided, Identify }

public sealed record PrinterRenaming(string Id, string Name);
