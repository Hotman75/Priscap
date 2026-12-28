using PrinterApp.Bridge.Contract;

namespace PrinterApp.App.Ink;

/// <summary>Chooses the one advice that the counters of this printer support. None is better than a guess.</summary>
internal static class InkTips
{
    /// <summary>Below, following the advice would change little.</summary>
    private const int LeastPercent = 20;

    /// <summary>Seen less often, it may be chance.</summary>
    private const int LeastEvents = 3;

    /// <summary>A day of a long rest must cost that many times a day of a shorter one: otherwise printing more often spares nothing.</summary>
    private const int CostlyRest = 2;

    /// <summary>Printing more often than the first would use more ink than it spares.</summary>
    private const int FewestDays = 3, MostDays = 14;

    /// <param name="spending">With what cost no cleaning: a rest that was free counts as much as another.</param>
    public static InkTip? Best(IReadOnlyList<InkSpending> spending)
    {
        var total = spending.Sum(s => s.Upkeep);
        if (total == 0) return null;
        var events = spending.GroupBy(s => s.Event).Select(Event.Of).ToList();
        return new[] { Standby(events, total), ShorterRests(events, total) }
            .Where(t => t?.Percent >= LeastPercent)
            .MaxBy(t => t!.Percent);
    }

    private static InkTip? Standby(List<Event> events, long total)
    {
        var starts = events.Where(e => e.Cause == InkCause.TurnedOn).ToList();
        return starts.Count(IsCostly) < LeastEvents ? null : new(InkCause.TurnedOn, Percent(starts, total), null);
    }

    /// <summary>The length is one that this printer was seen to bear: the rests up to it are compared with the longer ones.</summary>
    private static InkTip? ShorterRests(List<Event> events, long total)
    {
        var rests = events.Where(e => e.Cause == InkCause.PrintAfterRest).ToList();
        return rests.Select(r => r.Rest.Days).Distinct().Where(d => d is >= FewestDays and <= MostDays)
            .Select(days =>
            {
                var groups = rests.ToLookup(r => r.Rest.Days > days);
                var (longer, shorter) = (groups[true].ToList(), groups[false].ToList());
                if (longer.Count(IsCostly) < LeastEvents || shorter.Count < LeastEvents) return (Tip: (InkTip?)null, Spared: 0.0);
                var spared = longer.Sum(r => r.Upkeep) - PerDay(shorter) * longer.Sum(r => r.Rest.TotalDays);
                return PerDay(longer) < CostlyRest * PerDay(shorter) ? (null, 0) : (new(InkCause.PrintAfterRest, Percent(longer, total), days), spared);
            })
            .Where(c => c.Tip is not null)
            .OrderByDescending(c => c.Spared).Select(c => c.Tip).FirstOrDefault();
    }

    private static bool IsCostly(Event e) => e.Upkeep > 0;

    private static double PerDay(List<Event> rests) => rests.Sum(r => r.Upkeep) / rests.Sum(r => r.Rest.TotalDays);

    private static int Percent(List<Event> part, long total) => (int)Math.Round(100.0 * part.Sum(e => e.Upkeep) / total);

    private readonly record struct Event(InkCause Cause, long Upkeep, TimeSpan Rest)
    {
        /// <summary>One cartridge may have a cause of its own, such as being almost empty: the event keeps the heaviest one.</summary>
        public static Event Of(IEnumerable<InkSpending> spending)
        {
            var main = spending.GroupBy(s => s.Cause).MaxBy(g => g.Sum(s => s.Upkeep))!;
            return new(main.Key, main.Sum(s => s.Upkeep), main.First().Rest ?? TimeSpan.Zero);
        }
    }
}
