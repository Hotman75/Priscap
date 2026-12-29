using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>How many pages a printer prints each month, on average over the last year.</summary>
internal static class PrintingPace
{
    private const double DaysPerMonth = 365.25 / 12;

    /// <summary>Under it, one busy week would weigh too much.</summary>
    private static readonly TimeSpan Fewest = TimeSpan.FromDays(30);

    private static readonly TimeSpan Longest = TimeSpan.FromDays(365);

    /// <param name="readings">The oldest first.</param>
    /// <returns>Null when it was not followed for long enough.</returns>
    public static double? Of(IReadOnlyList<LevelReading> readings)
    {
        readings = [.. readings.Where(r => r.Counter != PageCounter.Standard)];
        if (readings.Count == 0) return null;
        var end = readings[^1].Until;
        var from = end - Longest;
        var count = new PageTally();
        foreach (var reading in readings.Where(r => r.Until >= from)) count.Note(reading);
        var since = readings.First(r => r.Until >= from).Since;
        var followed = end - (since > from ? since : from);
        return followed >= Fewest ? count.Pages / followed.TotalDays * DaysPerMonth : null;
    }
}
