namespace PrinterApp.App.Ink;

/// <summary>
/// Makes room among the readings of a printer that prints a lot: most of them only tell that a few more pages came out.
/// What is worked out from the others is the same: when each level moved, and the pages printed until then.
/// </summary>
internal static class LevelCondensing
{
    /// <summary>Well under <see cref="CartridgeYield.Unseen"/>: a larger gap would look like pages that were not seen.</summary>
    internal const int MostPagesApart = 50;

    /// <param name="readings">The oldest first. The first and the last stay.</param>
    public static void Condense(List<LevelReading> readings)
    {
        var kept = new List<LevelReading>();
        for (var i = 0; i < readings.Count; i++)
            if (i == 0 || i == readings.Count - 1 || !IsBetween(kept[^1], readings[i], readings[i + 1])) kept.Add(readings[i]);
        readings.Clear();
        readings.AddRange(kept);
    }

    private static bool IsBetween(LevelReading before, LevelReading one, LevelReading after) =>
        one.Counter == before.Counter && one.Counter == after.Counter
        && before.Pages <= one.Pages && one.Pages <= after.Pages && after.Pages - before.Pages <= MostPagesApart
        && one.Levels.SequenceEqual(before.Levels) && one.Levels.SequenceEqual(after.Levels);
}
