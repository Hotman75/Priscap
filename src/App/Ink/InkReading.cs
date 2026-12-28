using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>The counters of a printer as they stayed from one moment to another. Holds nothing that names the printer.</summary>
/// <param name="Since">When they were first read.</param>
/// <param name="Until">When they were last read, still the same.</param>
/// <param name="OnSince">When the printer was turned on, as of the first reading. Null when it does not say.</param>
/// <param name="PrintedAt">When this application last printed, as of the first reading, even if no page came out. Null when none is known.</param>
/// <param name="PrintedLater">When it last printed since then: the counters did not move, or were not read again yet.</param>
/// <param name="InterruptedAt">When a print that stopped on the way was over, noted like <paramref name="PrintedLater"/>.</param>
/// <param name="UnclearAt">The same for a print that nobody saw to its end.</param>
internal sealed record InkReading(DateTimeOffset Since, DateTimeOffset Until, DateTimeOffset? OnSince, DateTimeOffset? PrintedAt, long Pages, IReadOnlyList<CartridgeDrops> Drops, DateTimeOffset? PrintedLater = null, DateTimeOffset? InterruptedAt = null, DateTimeOffset? UnclearAt = null)
{
    public DateTimeOffset? LastPrintedAt => PrintedLater ?? PrintedAt;

    public bool HasSameCounters(InkReading other) => Pages == other.Pages && HasSameCartridges(other) && Drops.Zip(other.Drops).All(d => d.First with { Colors = d.Second.Colors } == d.Second);

    public bool HasSameCartridges(InkReading other) => Drops.Count == other.Drops.Count && Drops.Zip(other.Drops).All(d => d.First.Colors.SequenceEqual(d.Second.Colors));

    /// <summary>One of its counters is below what the other says.</summary>
    public bool IsBehind(InkReading other) =>
        Pages < other.Pages || (HasSameCartridges(other) && Drops.Zip(other.Drops).Any(d => d.First.Total < d.Second.Total || d.First.Upkeep < d.Second.Upkeep));
}
