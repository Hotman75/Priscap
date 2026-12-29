using PrinterApp.Bridge.Contract;

namespace PrinterApp.App.Ink;

/// <summary>
/// For the printers that do not count the ink of their cleanings: the share of the fall of each level
/// that came while no page was printed. It is the least they took: a cleaning made around a print, or between
/// two readings that a print separates, cannot be told apart from it.
/// </summary>
internal static class IdleLoss
{
    /// <summary>Levels move by steps, of ten percent for some printers: a few falls would say nothing.</summary>
    internal const int FewestFalls = 5, SmallestFall = 10;

    /// <summary>A smaller rise is a level that hesitates, not a new cartridge.</summary>
    private const int Hesitation = 3;

    /// <summary>A printer may tell the ink of a page a little after the page.</summary>
    private static readonly TimeSpan Settling = TimeSpan.FromMinutes(10);

    /// <param name="readings">The oldest first.</param>
    public static InkEstimate Of(IReadOnlyList<LevelReading> readings)
    {
        if (readings.Count == 0) return new((int)InkSummary.Enough.TotalDays, []);
        var left = InkSummary.Enough - (readings[^1].Until - readings[0].Since);
        if (left > TimeSpan.Zero) return new((int)Math.Ceiling(Math.Min(left.TotalDays, InkSummary.Enough.TotalDays)), []);
        return new(0, [.. FallsOf(readings).Where(f => f.Value.Count >= FewestFalls && f.Value.All >= SmallestFall)
            .Select(f => new CartridgeUse(f.Key.ColorList, (int)Math.Round(100.0 * f.Value.Idle / f.Value.All)))]);
    }

    private static Dictionary<CartridgeLevel, Falls> FallsOf(IReadOnlyList<LevelReading> readings)
    {
        var all = new Dictionary<CartridgeLevel, Falls>();
        var pagesSince = readings[0].Since;
        for (var i = 0; i < readings.Count; i++)
        {
            var reading = readings[i];
            var isSamePages = i == 0 || reading.HasSamePagesAs(readings[i - 1]);
            if (!isSamePages) pagesSince = reading.Since;
            // The fall came at any moment since the reading before: that one must already be far from the page.
            var isIdle = isSamePages && i > 0 && readings[i - 1].Until - pagesSince >= Settling;
            foreach (var level in reading.Levels.Where(l => l.IsInk))
            {
                var cartridge = level with { Percent = 0 };
                if (!all.TryGetValue(cartridge, out var falls)) all[cartridge] = falls = new(level.Percent);
                falls.Note(level.Percent, isIdle);
            }
        }
        return all;
    }

    private sealed class Falls(int lowest)
    {
        private int _lowest = lowest;
        private (int From, int Points, bool IsIdle)? _last;

        public int All { get; private set; }

        public int Idle { get; private set; }

        public int Count { get; private set; }

        public void Note(int percent, bool isIdle)
        {
            if (percent > _lowest + Hesitation) Rise(percent);
            if (percent >= _lowest) return;
            Count++;
            Add(_lowest - percent, isIdle);
            _last = (_lowest, _lowest - percent, isIdle);
            _lowest = percent;
        }

        /// <summary>
        /// Back to where it was, the last fall was no ink: a step that hesitates, or a cartridge taken out for a moment.
        /// Higher, it is a new cartridge.
        /// </summary>
        private void Rise(int percent)
        {
            if (_last is { } last && percent <= last.From + Hesitation)
            {
                Count--;
                Add(-last.Points, last.IsIdle);
                percent = Math.Min(percent, last.From);
            }
            _last = null;
            _lowest = percent;
        }

        private void Add(int points, bool isIdle)
        {
            All += points;
            if (isIdle) Idle += points;
        }
    }
}
