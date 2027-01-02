using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>
/// How many pages a full cartridge prints on this printer, cleanings included, from the falls of its level.
/// Counted from one fall to another: the level moves by steps, and what is left of a step cannot be seen.
/// </summary>
internal static class CartridgeYield
{
    /// <summary>In points of level: under it, the steps of the printer weigh too much.</summary>
    private const int FewestPoints = 20;

    private const int FewestPages = 20;

    /// <summary>A smaller rise is a level that hesitates, not a new cartridge.</summary>
    private const int Hesitation = 3;

    /// <summary>In points of level, for a pace that is worth comparing with.</summary>
    private const int FewestForPace = 10;

    /// <param name="readings">The oldest first.</param>
    /// <returns>By the key of the cartridge, without those that did not print enough.</returns>
    public static IReadOnlyDictionary<string, int> Of(IReadOnlyList<LevelReading> readings)
    {
        var all = new Dictionary<string, Track>();
        // The sum of the standard counters may be in any unit.
        readings = [.. readings.Where(r => r.Counter != PageCounter.Standard)];
        for (var i = 0; i < readings.Count; i++)
        {
            var reading = readings[i];
            // Another counter, or one that was put back to zero: pages of before and after cannot be subtracted.
            if (i > 0 && (reading.Counter != readings[i - 1].Counter || reading.Pages < readings[i - 1].Pages))
                foreach (var track in all.Values) track.Cut();
            foreach (var level in reading.Levels)
            {
                if (!all.TryGetValue(level.Key, out var track)) all[level.Key] = track = new(Unseen(level.Kind));
                track.Note(reading.Pages, level.Percent);
            }
        }
        foreach (var track in all.Values) track.Cut();
        return all.Select(t => (t.Key, Span: t.Value.Best)).Where(t => t.Span.IsEnough).ToDictionary(t => t.Key, t => Rounded(100.0 * t.Span.Pages / t.Span.Points));
    }

    /// <summary>Pages printed between two readings, while the app was closed, after which the cartridge may be another one.</summary>
    internal static int Unseen(PrinterSupplyKind kind) => kind == PrinterSupplyKind.Toner ? 500 : 100;

    /// <summary>To two digits: the levels are not more precise.</summary>
    internal static int Rounded(double pages)
    {
        if (pages < 1) return 0;
        var unit = Math.Pow(10, Math.Max(0, Math.Floor(Math.Log10(pages)) - 1));
        return (int)Math.Min(int.MaxValue, Math.Round(pages / unit) * unit);
    }

    private readonly record struct Span(long Pages, int Points)
    {
        public bool IsEnough => Points >= FewestPoints && Pages >= FewestPages;

        public static Span operator +(Span one, Span other) => new(one.Pages + other.Pages, one.Points + other.Points);
    }

    /// <summary>One place of the printer, whatever the cartridges that follow one another in it.</summary>
    /// <param name="unseen">Pages between two readings that leave a doubt about the cartridge.</param>
    private sealed class Track(int unseen)
    {
        private readonly List<(long Pages, int Percent)> _falls = [];
        private int? _lowest;

        /// <summary>The level before the last fall.</summary>
        private int? _before;

        private long? _lastPages;

        /// <summary>One for each cartridge, the last being the one in place: a large one is not mixed with a small one.</summary>
        private readonly List<Span> _cartridges = [default];

        /// <summary>The cartridge in place, or else the one before it that was measured, or else all of them.</summary>
        public Span Best => _cartridges.FindLast(c => c.IsEnough) is { IsEnough: true } one ? one : Total;

        private Span Total => _cartridges.Aggregate((a, b) => a + b);

        private Span Current => _falls.Count > 1 ? new(_falls[^1].Pages - _falls[0].Pages, _falls[0].Percent - _falls[^1].Percent) : default;

        public void Note(long pages, int percent)
        {
            if (MayBeAnother(pages)) Replace();
            _lastPages = pages;
            if (_lowest is { } lowest && percent > lowest + Hesitation)
            {
                // Back to where it was, the last fall was no print: a cartridge taken out for a moment.
                if (_before is { } before && percent <= before + Hesitation)
                {
                    _falls.RemoveAt(_falls.Count - 1);
                    Cut();
                }
                else
                {
                    Replace();
                }
            }
            if (percent >= _lowest) return;
            if (_lowest is not null) _falls.Add((pages, percent));
            (_before, _lowest) = (_lowest, percent);
        }

        /// <summary>Counts what was seen until now, and starts again.</summary>
        public void Cut()
        {
            _cartridges[^1] += Current;
            _falls.Clear();
            (_lowest, _before) = (null, null);
        }

        /// <summary>A new cartridge, or a doubt: nothing is counted across it.</summary>
        private void Replace()
        {
            Cut();
            _cartridges.Add(default);
        }

        /// <summary>So many pages came out unseen that what was left may not have been enough for them.</summary>
        private bool MayBeAnother(long pages)
        {
            if (_lastPages is not { } last || _lowest is not { } left || pages - last <= unseen) return false;
            var pace = Total + Current;
            return pace.Points < FewestForPace || pages - last >= (double)left * pace.Pages / pace.Points;
        }
    }
}
