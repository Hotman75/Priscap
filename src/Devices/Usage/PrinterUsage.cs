namespace PrinterApp.Devices.Usage;

/// <summary>What a printer has done since it was made, as far as it tells.</summary>
/// <param name="Pages">Everything it printed, copies included. Null when it does not say.</param>
/// <param name="Upkeep">Empty when it does not say where its ink goes.</param>
public sealed record PrinterUsage(PageCount? Pages, IReadOnlyList<InkUpkeep> Upkeep)
{
    /// <summary>False when the printer was asked and stayed silent: it may tell more another time.</summary>
    public bool HasAnswered { get; init; } = true;

    /// <summary>What <see cref="Upkeep"/> is computed from.</summary>
    public IReadOnlyList<CartridgeDrops> Drops { get; init; } = [];

    public static PrinterUsage Unknown { get; } = new(null, []);
}

/// <summary>Two counters of the same printer do not have to agree: only numbers of the same one are compared.</summary>
public sealed record PageCount(long Number, PageCounter Counter);

public enum PageCounter
{
    Hp,

    /// <summary>The standard counters added up: they may count sheets, lines or the passes of each color.</summary>
    Standard,

    /// <summary>The only standard counter of the printer, which it says to be in printed sides.</summary>
    Impressions,
}

/// <summary>The share of the ink of a cartridge that went to cleaning rather than to paper, in drops: their sizes are not told.</summary>
/// <param name="Colors">As #RRGGBB; empty when the name of the color is not known.</param>
/// <param name="Percent">From 0 to 100, computed from the counters of the printer.</param>
public sealed record InkUpkeep(IReadOnlyList<string> Colors, int Percent);
