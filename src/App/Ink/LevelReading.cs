using System.Text.Json.Serialization;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>The levels of the cartridges at one number of pages.</summary>
/// <param name="Since">When they were first seen so.</param>
/// <param name="Until">When they were last seen so.</param>
internal sealed record LevelReading(DateTimeOffset Since, DateTimeOffset Until, long Pages, PageCounter Counter, IReadOnlyList<CartridgeLevel> Levels)
{
    public bool IsSameAs(LevelReading other) => HasSamePagesAs(other) && Levels.SequenceEqual(other.Levels);

    public bool HasSamePagesAs(LevelReading other) => Pages == other.Pages && Counter == other.Counter;

    /// <summary>False for what a damaged file may hold.</summary>
    [JsonIgnore]
    public bool IsWhole => Levels is not null && Levels.All(l => l is { Colors: not null });
}

/// <param name="Colors">In the form #RRGGBB, one after the other: a text compares by its content.</param>
/// <param name="Place">Among the cartridges of these colors, measured or not.</param>
/// <param name="Percent">What is left.</param>
internal sealed record CartridgeLevel(string Colors, int Place, int Percent)
{
    /// <summary>Only ink whose level is measured, and whose colors are known: the rest could not be named.</summary>
    public static IReadOnlyList<CartridgeLevel> Of(IEnumerable<PrinterSupply> supplies) =>
        [.. supplies.Where(s => s is { Kind: PrinterSupplyKind.Ink, Colors.Count: > 0 })
            .GroupBy(s => string.Concat(s.Colors), (colors, same) => same.Select((s, place) => (s.Percent, Colors: colors, Place: place)))
            .SelectMany(inks => inks).Where(i => i.Percent is not null).Select(i => new CartridgeLevel(i.Colors, i.Place, i.Percent!.Value))];

    [JsonIgnore]
    public IReadOnlyList<string> ColorList => [.. Colors.Split('#', StringSplitOptions.RemoveEmptyEntries).Select(c => $"#{c}")];
}
