using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>The drops used between two readings.</summary>
/// <param name="Upkeep">Counted in <paramref name="Total"/> too.</param>
internal sealed record InkSpending(DateTimeOffset At, IReadOnlyList<string> Colors, InkCause Cause, long Upkeep, long Total);

/// <summary>Tells what the ink was used for, from readings that follow each other. What cannot be told apart is said to be unseen.</summary>
internal static class InkCauses
{
    /// <summary>Beyond, a print and something else may have happened between two readings.</summary>
    internal static readonly TimeSpan Close = TimeSpan.FromHours(1);

    /// <summary>
    /// How long what follows a print, or the printer being turned on, belongs to it. Measured on a real
    /// printer: it goes on looking after its head for some minutes after a print.
    /// </summary>
    internal static readonly TimeSpan Aftermath = TimeSpan.FromMinutes(15);

    internal static readonly TimeSpan Rest = TimeSpan.FromDays(1);

    /// <summary>The time the printer has been on is told in seconds, and read a moment after the counters.</summary>
    private static readonly TimeSpan ClockMargin = TimeSpan.FromMinutes(1);

    /// <param name="readings">The oldest first.</param>
    public static IEnumerable<InkSpending> Of(IReadOnlyList<InkReading> readings)
    {
        if (readings.Count == 0) yield break;
        var last = LastPrint.Before(readings[0]);
        for (var i = 1; i < readings.Count; i++)
        {
            var (before, after) = (readings[i - 1], readings[i]);
            // A print that moved no counter.
            if (before.LastPrintedAt is { } unnoticed && unnoticed > last.Latest) last = new(unnoticed, unnoticed, InkCause.Unseen);
            var isBlind = after.Since < before.Until || (HasPrinted(before, after) && after.Since - before.Until > Close);
            var cause = isBlind ? InkCause.Unseen : CauseOf(before, after, last);
            if (HasPrinted(before, after)) last = new(before.Until, after.Since, cause);
            if (!before.HasSameCartridges(after)) continue;
            foreach (var (old, now) in before.Drops.Zip(after.Drops))
            {
                // Counters that go back were reset: nothing can be computed.
                if (now.Total < old.Total || now.Upkeep < old.Upkeep || (now.Total, now.Upkeep) == (old.Total, old.Upkeep)) continue;
                yield return new(after.Since, now.Colors, isBlind ? cause : CauseOf(old, now) ?? cause, now.Upkeep - old.Upkeep, now.Total - old.Total);
            }
        }
    }

    private static bool HasPrinted(InkReading before, InkReading after) => after.Pages != before.Pages || after.PrintedAt > before.Until;

    /// <summary>A number that was not told before has not changed.</summary>
    private static InkCause? CauseOf(CartridgeDrops old, CartridgeDrops now) =>
        old.Cartridges is { } cartridge && now.Cartridges is { } next && next != cartridge ? InkCause.NewCartridge
        : old.LowInk is { } low && now.LowInk is { } lower && lower != low ? InkCause.LowInk
        : null;

    private static InkCause CauseOf(InkReading before, InkReading after, LastPrint last)
    {
        var wasTurnedOn = after.OnSince > before.Until + ClockMargin;
        var isStarting = after.Since - after.OnSince <= Aftermath;
        if (HasPrinted(before, after))
        {
            if (wasTurnedOn || isStarting) return InkCause.Unseen;
            return before.Until - last.Latest >= Rest ? InkCause.PrintAfterRest : before.Until - last.Earliest < Rest ? InkCause.Print : InkCause.Unseen;
        }
        if (wasTurnedOn) return InkCause.TurnedOn;
        if (after.Since - last.Latest <= Aftermath) return last.Cause;
        if (isStarting) return InkCause.TurnedOn;
        // The end of a print or of a start may be mixed with what came later; and without the time it has been on, it may have been turned on.
        var mayBeMixed = before.Until - last.Latest < Aftermath || before.Until - after.OnSince < Aftermath;
        return mayBeMixed || after.OnSince is null ? InkCause.Unseen : InkCause.Alone;
    }

    /// <summary>The moment of a print is only known between two readings.</summary>
    /// <param name="Cause">Why the ink around it was used.</param>
    private readonly record struct LastPrint(DateTimeOffset Earliest, DateTimeOffset Latest, InkCause Cause)
    {
        /// <summary>Another computer may have printed just before the first reading. Without a print of this application, the last one may be years old.</summary>
        public static LastPrint Before(InkReading first) => new(first.PrintedAt ?? DateTimeOffset.MinValue, first.Since, InkCause.Unseen);
    }
}
