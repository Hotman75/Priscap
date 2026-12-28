using PrinterApp.Bridge.Contract;

namespace PrinterApp.App.Ink;

/// <summary>What the readings of a printer tell of its cleanings.</summary>
/// <param name="Watched">From the first reading to the last.</param>
/// <param name="Causes">The heaviest first, what is not known last.</param>
internal sealed record InkSummary(TimeSpan Watched, long Pages, IReadOnlyList<InkCauseShare> Causes, InkTip? Tip)
{
    /// <summary>Before, one long cleaning would hide all the rest.</summary>
    internal static readonly TimeSpan Enough = TimeSpan.FromDays(30);

    /// <param name="readings">The oldest first.</param>
    public static InkSummary Of(IReadOnlyList<InkReading> readings)
    {
        if (readings.Count == 0) return new(TimeSpan.Zero, 0, [], null);
        var watched = readings[^1].Until - readings[0].Since;
        // A counter that went back was reset.
        var pages = readings.Zip(readings.Skip(1), (before, after) => Math.Max(0, after.Pages - before.Pages)).Sum();
        var spending = InkCauses.Of(readings).Where(s => s.Upkeep > 0).ToList();
        var total = spending.Sum(s => s.Upkeep);
        var causes = spending.GroupBy(s => s.Cause)
            .Select(g => new InkCauseShare(g.Key, (int)Math.Round(100.0 * g.Sum(s => s.Upkeep) / total)))
            .Where(c => c.Percent > 0)
            .OrderBy(c => c.Cause == InkCause.Unseen).ThenByDescending(c => c.Percent)
            .ToList();
        return new(watched > TimeSpan.Zero ? watched : TimeSpan.Zero, pages, causes, InkTips.Best(spending));
    }

    public InkWatch ToWatch(int? reminderDays)
    {
        var isEnough = Watched >= Enough;
        return new((int)Watched.TotalDays, isEnough ? 0 : (int)Math.Ceiling((Enough - Watched).TotalDays), Pages, isEnough ? Causes : [], isEnough ? Tip : null, reminderDays);
    }
}
