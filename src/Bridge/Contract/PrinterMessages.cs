namespace PrinterApp.Bridge.Contract;

public sealed record PrinterReference(string Id);

/// <param name="SelectedId">Null when there is no printer.</param>
public sealed record PrinterList(IReadOnlyList<PrinterCard> Printers, string? SelectedId);

/// <summary>A printer the user keeps, with what is known of it now.</summary>
/// <param name="Address">Where it was last, to be shown only.</param>
/// <param name="PictureUrl">Internal address of the picture given by the printer itself.</param>
/// <param name="HasInk">Ink dries, toner does not. Null until the printer tells what it has; remembered when it is off.</param>
/// <param name="Pause">Null when it printed lately, when nothing is known of it, and when it has no ink to dry.</param>
public sealed record PrinterCard(
    string Id, string Name, string? Model, string? Address, IReadOnlyList<PrinterAbility> Abilities, string? PictureUrl, PrinterHealth Health,
    bool? HasInk, PrinterPause? Pause);

public enum PrinterAbility { Print, Color, TwoSided, Borderless, Scan, Feeder, FeederTwoSided, Identify }

public sealed record PrinterRenaming(string Id, string Name);
