using PrinterApp.Bridge.Contract;

namespace PrinterApp.App.Ink;

/// <summary>Measures the ink of each print of this application, apart from the cleanings around it. A doubt leaves it unmeasured.</summary>
internal static class PrintInkMeter
{
    /// <summary>How long before a print its counters are read, at most: later, something else may have moved them.</summary>
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(2);

    /// <param name="readings">The oldest first.</param>
    public static IEnumerable<PrintInk> Of(IReadOnlyList<InkReading> readings)
    {
        if (readings.Count == 0) yield break;
        var spending = InkCauses.Of(readings).ToLookup(s => s.At);
        // Nobody knows what was printed just before the first reading.
        var previous = readings[0].Since;
        for (var i = 1; i < readings.Count; i++)
        {
            var (before, after) = (readings[i - 1], readings[i]);
            // A print that moved no counter leaves its trace on the reading before it only.
            if (before.LastPrintedAt is { } unnoticed && unnoticed <= before.Until && unnoticed > previous) previous = unnoticed;
            if (before.Prints?.After is { } earlier && earlier > previous) previous = earlier;
            if (!InkCauses.HasPrinted(before, after)) continue;
            // Another computer may have printed: its pages are not a print of this application, but they are the last ones.
            if (after.PrintedAt > before.Until && after.Pages > before.Pages)
            {
                var end = EndOf(i, readings, spending);
                var pages = readings[end].Pages - before.Pages;
                var drops = before.IsQuietAfter(previous) && IsSeenWhole(before, after, readings[end], pages) && IsOnlyPrint(i, end, readings, spending) ? Difference(before, readings[end]) : [];
                // More ink for the upkeep than in all: these counters do not mean what is expected.
                if (drops.Any(d => d.Content < 0)) drops = [];
                var ended = before.Prints?.Ended;
                yield return new(ended ?? after.Since, pages, drops.Count > 0, drops, ended is not null);
            }
            previous = after.Since;
        }
    }

    /// <summary>The last reading that shows this print and nothing else.</summary>
    private static int EndOf(int first, IReadOnlyList<InkReading> readings, ILookup<DateTimeOffset, InkSpending> spending)
    {
        var end = first;
        var ended = readings[first - 1].Prints?.Ended;
        // Once it is settled, what comes next cannot be of this print.
        while (end + 1 < readings.Count
            && !(ended is { } over && readings[end].IsSettledAfter(over))
            && !InkCauses.HasPrinted(readings[end], readings[end + 1])
            && readings[end + 1].Since - readings[first].Since <= InkCauses.Aftermath
            && spending[readings[end + 1].Since].All(s => s.Event == first))
            end++;
        return end;
    }

    /// <summary>Read just before it began and once its cleanings were over, with its pages and no other.</summary>
    private static bool IsSeenWhole(InkReading before, InkReading first, InkReading last, long pages) =>
        before.Prints is { Ended: { } ended } prints && prints.Begun - before.Until <= Fresh && prints.Pages == pages && first.Since - ended <= InkCauses.Aftermath && last.IsSettledAfter(ended);

    private static bool IsOnlyPrint(int first, int end, IReadOnlyList<InkReading> readings, ILookup<DateTimeOffset, InkSpending> spending)
    {
        for (var i = first; i <= end; i++)
        {
            // It may have been turned off and on, which makes it clean itself.
            if (readings[i].OnSince is not { } on || on > readings[i - 1].Until) return false;
            // Another cartridge, or a counter that was reset.
            if (!readings[i].HasSameCartridges(readings[i - 1]) || readings[i].IsBehind(readings[i - 1])) return false;
            // Told even when no drop was counted with it.
            if (readings[i - 1].Drops.Zip(readings[i].Drops).Any(d => InkCauses.CauseOf(d.First, d.Second) is not null)) return false;
            if (!spending[readings[i].Since].All(s => s.Cause is InkCause.Print or InkCause.PrintAfterRest)) return false;
        }
        return true;
    }

    private static List<PrintDrops> Difference(InkReading before, InkReading after) =>
        [.. before.Drops.Zip(after.Drops, (old, now) =>
        {
            var upkeep = now.Upkeep - old.Upkeep;
            return new PrintDrops(now.Colors, now.Total - old.Total - upkeep, upkeep);
        })];
}
