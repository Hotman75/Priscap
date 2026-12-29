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
/// <param name="Prints">What this application printed since the last reading. Null when it printed nothing.</param>
internal sealed record InkReading(DateTimeOffset Since, DateTimeOffset Until, DateTimeOffset? OnSince, DateTimeOffset? PrintedAt, long Pages, IReadOnlyList<CartridgeDrops> Drops, DateTimeOffset? PrintedLater = null, DateTimeOffset? InterruptedAt = null, DateTimeOffset? UnclearAt = null, OwnPrints? Prints = null)
{
    private static readonly TimeSpan Held = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan Settling = TimeSpan.FromMinutes(9);

    public DateTimeOffset? LastPrintedAt => PrintedLater ?? PrintedAt;

    /// <summary>Long enough to say that the printer is done looking after its head, after a print that was over at that moment.</summary>
    /// <remarks>Measured on a real printer: its last cleaning came between eight seconds and eight minutes after the page.</remarks>
    public bool IsSettledAfter(DateTimeOffset print) => Until - Since >= Held && Until - print >= Settling;

    /// <summary>What followed that print is over: it was seen, or enough time has gone by.</summary>
    public bool IsQuietAfter(DateTimeOffset print) => IsSettledAfter(print) || Until - print >= InkCauses.Aftermath;

    public bool HasSameCounters(InkReading other) => Pages == other.Pages && HasSameCartridges(other) && Drops.Zip(other.Drops).All(d => d.First with { Colors = d.Second.Colors } == d.Second);

    /// <summary>They have as many, of the same colors: not that none was replaced.</summary>
    public bool HasSameCartridges(InkReading other) => Drops.Count == other.Drops.Count && Drops.Zip(other.Drops).All(d => d.First.Colors.SequenceEqual(d.Second.Colors));

    /// <summary>One of its counters is below what the other says.</summary>
    public bool IsBehind(InkReading other) =>
        Pages < other.Pages || (HasSameCartridges(other) && Drops.Zip(other.Drops).Any(d => d.First.Total < d.Second.Total || d.First.Upkeep < d.Second.Upkeep));
}
