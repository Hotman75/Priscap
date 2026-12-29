using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>The drops used between two readings.</summary>
/// <param name="Upkeep">Counted in <paramref name="Total"/> too.</param>
/// <param name="Event">The same for all that one event used: each cartridge, and what followed.</param>
/// <param name="Rest">For a print after a rest: at least how long it lasted.</param>
internal sealed record InkSpending(DateTimeOffset At, IReadOnlyList<string> Colors, InkCause Cause, long Upkeep, long Total, int Event, TimeSpan? Rest);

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
        var start = (On: DateTimeOffset.MinValue, Event: 0);
        for (var i = 1; i < readings.Count; i++)
        {
            var (before, after) = (readings[i - 1], readings[i]);
            // A print that moved no counter. One noted after the last look at them is the one these readings surround.
            if (before.LastPrintedAt is { } unnoticed && unnoticed > last.Latest && unnoticed <= before.Until)
                last = new(unnoticed, unnoticed, IsInterrupted(before, after) && unnoticed - last.Earliest < Rest ? InkCause.Interrupted : InkCause.Unseen, i, null);
            var isBlind = after.Since < before.Until || (HasPrinted(before, after) && after.Since - before.Until > Close);
            var cause = isBlind ? InkCause.Unseen : CauseOf(before, after, last);
            var hasPrinted = HasPrinted(before, after);
            if (hasPrinted) last = new(before.Until, after.Since, cause, i, cause == InkCause.PrintAfterRest ? before.Until - last.Latest : null);
            var isOfLast = hasPrinted || (cause == last.Cause && after.Since - last.Latest <= Aftermath);
            // Read several times while it gets ready: still one start.
            if (cause == InkCause.TurnedOn && after.OnSince is { } on && (on - start.On).Duration() > ClockMargin) start = (on, i);
            if (!before.HasSameCartridges(after)) continue;
            foreach (var (old, now) in before.Drops.Zip(after.Drops))
            {
                // Counters that go back were reset: nothing can be computed.
                if (now.Total < old.Total || now.Upkeep < old.Upkeep || (now.Total, now.Upkeep) == (old.Total, old.Upkeep)) continue;
                yield return new(after.Since, now.Colors, isBlind ? cause : CauseOf(old, now) ?? cause, now.Upkeep - old.Upkeep, now.Total - old.Total, isOfLast ? last.Event : cause == InkCause.TurnedOn ? start.Event : i, isOfLast ? last.Rest : null);
            }
        }
    }

    /// <summary>The last print stopped on the way. The printer may count its page, or its ink, some time after it is over.</summary>
    private static bool IsInterrupted(InkReading before, InkReading after) =>
        before.InterruptedAt is { } at && at >= before.LastPrintedAt && (at > before.Until || after.Since - at <= Aftermath) && !MayGoOn(before.UnclearAt, before);

    /// <summary>What followed that print was perhaps not over when the counters were read, or nobody has read them since.</summary>
    private static bool MayGoOn(DateTimeOffset? print, InkReading before) => before.Until - print < Aftermath;

    /// <summary>By any computer, or by this application even if no page came out.</summary>
    internal static bool HasPrinted(InkReading before, InkReading after) => after.Pages != before.Pages || after.PrintedAt > before.Until;

    /// <summary>A number that was not told before has not changed.</summary>
    internal static InkCause? CauseOf(CartridgeDrops old, CartridgeDrops now) =>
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
            var isInterrupted = IsInterrupted(before, after);
            // Its page is counted late: its cause was told with its ink, or when nothing had moved yet.
            if (isInterrupted && before.InterruptedAt <= before.Until && last.Latest >= before.InterruptedAt) return last.Cause;
            // Another print followed too soon to be told apart from it.
            if (!isInterrupted && (MayGoOn(before.InterruptedAt, before) || MayGoOn(before.UnclearAt, before))) return InkCause.Unseen;
            // After a rest too, the two cannot be told apart.
            if (before.Until - last.Latest >= Rest) return isInterrupted ? InkCause.Unseen : InkCause.PrintAfterRest;
            return before.Until - last.Earliest >= Rest ? InkCause.Unseen : isInterrupted ? InkCause.Interrupted : InkCause.Print;
        }
        // On for long, it may have cleaned itself since for another reason.
        if (wasTurnedOn) return after.Since - after.OnSince <= Close ? InkCause.TurnedOn : InkCause.Unseen;
        if (after.Since - last.Latest <= Aftermath) return last.Cause;
        if (isStarting) return InkCause.TurnedOn;
        // The end of a print or of a start may be mixed with what came later; and without the time it has been on, it may have been turned on.
        var mayBeMixed = before.Until - last.Latest < Aftermath || before.Until - after.OnSince < Aftermath;
        return mayBeMixed || after.OnSince is null ? InkCause.Unseen : InkCause.Alone;
    }

    /// <summary>The moment of a print is only known between two readings.</summary>
    /// <param name="Cause">Why the ink around it was used.</param>
    /// <param name="Event">See <see cref="InkSpending"/>.</param>
    private readonly record struct LastPrint(DateTimeOffset Earliest, DateTimeOffset Latest, InkCause Cause, int Event, TimeSpan? Rest)
    {
        /// <summary>Another computer may have printed just before the first reading. Without a print of this application, the last one may be years old.</summary>
        public static LastPrint Before(InkReading first) => new(first.PrintedAt ?? DateTimeOffset.MinValue, first.Since, InkCause.Unseen, 0, null);
    }
}
