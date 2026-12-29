using System.Globalization;
using System.Text.Json.Serialization;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>The levels of the cartridges at one number of pages.</summary>
/// <param name="Since">When they were first seen so.</param>
/// <param name="Until">When they were last seen so.</param>
internal sealed record LevelReading(DateTimeOffset Since, DateTimeOffset Until, long Pages, PageCounter Counter, IReadOnlyList<CartridgeLevel> Levels)
{
    /// <summary>How many cartridges the printer had, with those that did not tell their level. Zero when it was not written.</summary>
    public int Cartridges { get; init; }

    public bool IsSameAs(LevelReading other) => HasSamePagesAs(other) && Cartridges == other.Cartridges && Levels.SequenceEqual(other.Levels);

    public bool HasSamePagesAs(LevelReading other) => Pages == other.Pages && Counter == other.Counter;

    /// <summary>False for what a damaged file may hold.</summary>
    [JsonIgnore]
    public bool IsWhole => Levels is not null && Levels.All(l => l is { Colors: not null });
}

/// <param name="Colors">In the form #RRGGBB, one after the other: a text compares by its content.</param>
/// <param name="Place">Among the cartridges of these colors, measured or not.</param>
/// <param name="Percent">What is left.</param>
/// <param name="Kind">Ink or toner. Ink when it was not written: only ink used to be kept.</param>
internal sealed record CartridgeLevel(string Colors, int Place, int Percent, PrinterSupplyKind Kind = PrinterSupplyKind.Ink)
{
    /// <summary>Only ink and toner whose level is measured, and whose colors are known: the rest could not be named.</summary>
    public static IReadOnlyList<CartridgeLevel> Of(IEnumerable<PrinterSupply> supplies) => [.. NamedOf(supplies).Select(n => n.Level)];

    /// <summary>The same, each with the name that the printer gives.</summary>
    public static IEnumerable<(CartridgeLevel Level, string Name)> NamedOf(IEnumerable<PrinterSupply> supplies) =>
        AllOf(supplies).Where(c => c.IsMeasured).Select(c => (c.Level, c.Name));

    /// <summary>The same with those whose level is not told, as if they were empty.</summary>
    public static IEnumerable<(CartridgeLevel Level, string Name, bool IsMeasured)> AllOf(IEnumerable<PrinterSupply> supplies) =>
        supplies.Where(s => IsCartridge(s) && s.Colors.Count > 0)
            .GroupBy(s => (s.Kind, Colors: string.Concat(s.Colors)), (same, all) => all.Select((s, place) => (Supply: s, same.Colors, Place: place)))
            .SelectMany(all => all)
            .Select(s => (new CartridgeLevel(s.Colors, s.Place, s.Supply.Percent ?? 0, s.Supply.Kind), s.Supply.Name, s.Supply.Percent is not null));

    public static bool IsCartridge(PrinterSupply supply) => supply.Kind is PrinterSupplyKind.Ink or PrinterSupplyKind.Toner;

    /// <summary>The cartridge itself, whatever is left in it.</summary>
    [JsonIgnore]
    public string Key => $"{Kind}{Colors}:{Place}";

    /// <summary>The cartridge of a key, with no level. Null for what is not a key.</summary>
    public static CartridgeLevel? OfKey(string key)
    {
        var (color, place) = (key.IndexOf('#', StringComparison.Ordinal), key.LastIndexOf(':'));
        return color > 0 && place > color && Enum.TryParse<PrinterSupplyKind>(key[..color], out var kind) && int.TryParse(key[(place + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? new(key[color..place], number, 0, kind)
            : null;
    }

    [JsonIgnore]
    public bool IsInk => Kind == PrinterSupplyKind.Ink;

    [JsonIgnore]
    public IReadOnlyList<string> ColorList => [.. Colors.Split('#', StringSplitOptions.RemoveEmptyEntries).Select(c => $"#{c}")];
}
