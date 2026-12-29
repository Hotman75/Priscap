using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>One cartridge in its place, from the first time it was seen to the first time another was.</summary>
/// <param name="Until">Null for the one in place.</param>
/// <param name="Pages">Null when they could not be counted.</param>
/// <param name="IsAtLeast">Some of its pages were not seen.</param>
/// <param name="IsUnsure">There may have been several cartridges, one after the other.</param>
/// <param name="After">When the one before was last seen: it may have been put in at any moment since.</param>
/// <param name="LastSeen">It may have been taken out at any moment since.</param>
internal sealed record Stay(
    DateTimeOffset Since, DateTimeOffset? Until, bool IsFirst, long? Pages, bool IsAtLeast, bool IsUnsure, DateTimeOffset After, DateTimeOffset LastSeen);

/// <summary>
/// Tells the cartridges that followed one another from the rises of their level.
/// Apart from <see cref="CartridgeYield"/>, which leaves out all that is doubtful: here every cartridge is told, with its doubts.
/// </summary>
internal static class CartridgeStays
{
    /// <summary>In points of level: a smaller rise is the same cartridge, whose level is told otherwise.</summary>
    private const int Rise = 10;

    /// <summary>Back this close to where it was, it is the cartridge that was taken out for a moment.</summary>
    private const int Hesitation = 3;

    /// <summary>A fall this large, with pages printed since, is a real one: the level that comes back is that of a new cartridge.</summary>
    private const int RealFall = 20;

    private const int PagesOfRealFall = 10;

    private const int Full = 90;

    /// <summary>In points of level, for a pace that is worth comparing with.</summary>
    private const int FewestForPace = 10;

    /// <summary>The part of its pages that may be missing before they are told as a least.</summary>
    private const double Negligible = 0.05;

    /// <param name="readings">The oldest first.</param>
    /// <returns>By the key of the cartridge, the oldest first.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<Stay>> Of(IReadOnlyList<LevelReading> readings)
    {
        var places = new Dictionary<string, Place>();
        var count = new PageTally();
        foreach (var reading in readings)
        {
            count.Note(reading);
            foreach (var level in reading.Levels)
            {
                if (!places.TryGetValue(level.Key, out var place)) places[level.Key] = place = new(CartridgeYield.Unseen(level.Kind));
                place.Note(reading, level.Percent, count);
            }
        }
        return places.ToDictionary(p => p.Key, IReadOnlyList<Stay> (p) => p.Value.Stays());
    }

    /// <summary>The cartridge being followed.</summary>
    private sealed class Current(LevelReading reading, DateTimeOffset after, bool isFirst, int percent, PageTally count)
    {
        public DateTimeOffset LastSeen = reading.Until;
        public int Lowest = percent;
        public int Fallen;
        public long LastPages = count.Pages;
        public int LastBreaks = count.Breaks;
        public bool IsCounted = count.IsCounted;
        public bool IsUnsure;

        /// <summary>Pages that may be its own or those of its neighbour.</summary>
        public long Unattributed;

        /// <summary>The level before the last fall, and the pages printed until then.</summary>
        public (int Percent, long Pages)? Before;

        private readonly long _firstPages = count.Pages;
        private readonly int _firstBreaks = count.Breaks;

        public long Printed => LastPages - _firstPages;

        public Stay Until(DateTimeOffset? end) => new(
            reading.Since, end, isFirst, IsCounted ? Printed : null,
            isFirst || LastBreaks != _firstBreaks || Unattributed > Printed * Negligible, IsUnsure, after, LastSeen);
    }

    /// <summary>One place of the printer.</summary>
    /// <param name="unseen">Pages between two readings that leave a doubt about the cartridge.</param>
    private sealed class Place(int unseen)
    {
        private readonly List<Stay> _done = [];
        private Current? _now;

        public List<Stay> Stays() => _now is null ? _done : [.. _done, _now.Until(null)];

        public void Note(LevelReading reading, int percent, PageTally count)
        {
            if (_now is not { } now)
            {
                _now = new(reading, reading.Since, isFirst: true, percent, count);
                return;
            }
            if (IsAnother(now, percent, count.Pages))
            {
                var between = count.Pages - now.LastPages;
                var isBroken = count.Breaks != now.LastBreaks;
                now.Unattributed += between;
                if (isBroken) now.LastBreaks = count.Breaks;
                _done.Add(now.Until(reading.Since));
                _now = new(reading, now.LastSeen, isFirst: false, percent, count) { Unattributed = between };
                return;
            }
            if (MayBeAnother(now, count.Pages)) now.IsUnsure = true;
            if (percent > now.Lowest + Rise)
            {
                // The cartridge is back: what looked like a fall was none.
                now.Fallen -= now.Before!.Value.Percent - now.Lowest;
                (now.Lowest, now.Before) = (percent, null);
            }
            else if (percent < now.Lowest)
            {
                now.Fallen += now.Lowest - percent;
                (now.Before, now.Lowest) = ((now.Lowest, now.LastPages), percent);
            }
            (now.LastSeen, now.LastPages, now.LastBreaks) = (reading.Until, count.Pages, count.Breaks);
            now.IsCounted |= count.IsCounted;
        }

        private static bool IsAnother(Current now, int percent, long pages)
        {
            if (percent <= now.Lowest + Rise) return false;
            if (now.Before is not { } before || percent > before.Percent + Hesitation) return true;
            return percent >= Full && before.Percent - now.Lowest >= RealFall && pages - before.Pages >= PagesOfRealFall;
        }

        /// <summary>So many pages came out unseen that what was left may not have been enough for them.</summary>
        private bool MayBeAnother(Current now, long pages)
        {
            var missed = pages - now.LastPages;
            return missed > unseen && (now.Fallen < FewestForPace || missed >= (double)now.Lowest * now.Printed / now.Fallen);
        }
    }
}
