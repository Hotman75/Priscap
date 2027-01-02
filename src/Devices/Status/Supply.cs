using System.Text.RegularExpressions;

namespace PrinterApp.Devices.Status;

public enum SupplyKind
{
    Other,
    Ink,
    Toner,

    /// <summary>Collects the used ink or toner: it fills up.</summary>
    Waste,

    /// <summary>A part that wears out: fuser, belt, rollers.</summary>
    Part,

    /// <summary>The drum of a laser printer, when it is sold apart from the toner.</summary>
    Drum,
}

public enum SupplyState
{
    Unknown,
    Good,

    /// <summary>To be replaced soon. For a waste container: nearly full.</summary>
    Low,

    /// <summary>For a waste container: full.</summary>
    Empty,
}

/// <summary>A cartridge, a toner, a waste container or a part.</summary>
/// <param name="Name">The one the printer gives; it may be empty.</param>
/// <param name="Colors">In the form #RRGGBB; several for a tri-color cartridge, none when unknown.</param>
/// <param name="Percent">What is left, or how full a waste container is. Null when the printer does not measure it.</param>
public sealed partial record Supply(string Name, SupplyKind Kind, IReadOnlyList<string> Colors, int? Percent, SupplyState State)
{
    /// <summary>For the printers that do not say from which level they warn.</summary>
    private const int UsualLowLevel = 10;

    /// <summary>Searching a serial number in an endless name would take seconds.</summary>
    private const int LongestName = 256;

    /// <param name="low">The level from which the printer warns. For a waste container: from which it is nearly full.</param>
    internal static Supply Create(string? name, SupplyKind kind, IReadOnlyList<string> colors, int? percent, int? low = null)
    {
        var limit = low is > 0 and < 100 ? low.Value : kind == SupplyKind.Waste ? 100 - UsualLowLevel : UsualLowLevel;
        var state = (kind, percent) switch
        {
            (_, null) => SupplyState.Unknown,
            (SupplyKind.Waste, >= 100) or (not SupplyKind.Waste, 0) => SupplyState.Empty,
            (SupplyKind.Waste, var full) => full >= limit ? SupplyState.Low : SupplyState.Good,
            (_, var left) => left <= limit ? SupplyState.Low : SupplyState.Good,
        };
        return new(PublicName(name), kind, colors, percent, state);
    }

    /// <param name="type">In the words of the standards: "ink-cartridge", "inkCartridge", "wasteToner"...</param>
    internal static SupplyKind KindOf(string? type)
    {
        var word = type?.Replace("-", "", StringComparison.Ordinal).ToLowerInvariant() ?? "";
        if (word.Contains("waste", StringComparison.Ordinal)) return SupplyKind.Waste;
        if (word.StartsWith("ink", StringComparison.Ordinal)) return SupplyKind.Ink;
        if (word.StartsWith("toner", StringComparison.Ordinal)) return SupplyKind.Toner;
        if (word.StartsWith("opc", StringComparison.Ordinal)) return SupplyKind.Drum;
        string[] parts = ["developer", "fuser", "corona", "cleaner", "transfer", "belt", "roller"];
        return parts.Any(p => word.Contains(p, StringComparison.Ordinal)) ? SupplyKind.Part : SupplyKind.Other;
    }

    /// <summary>Some printers put the serial number of the cartridge in its name: it is private.</summary>
    private static string PublicName(string? name) => 
        DeviceWords.Short(SerialNumber().Replace(name is { Length: > LongestName } ? name[..LongestName] : name ?? "", ""));

    [GeneratedRegex(@"[\s,;(/-]*\b(S/N|SN(?=[A-Z]*\d|[^A-Z])|serial)(?=.*\d).*$", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex SerialNumber();
}
