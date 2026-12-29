using PrinterApp.App.Ink;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Usage;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class CartridgeStayTests
{
    private const string Black = "Ink#000000:0";

    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_level_that_goes_back_up_is_a_new_cartridge()
    {
        var stays = StaysOf([(0, 60), (50, 30), (100, 10), (102, 100), (160, 80), (300, 5), (301, 98), (330, 90)]);
        Assert.Equal(3, stays.Count);
        // Already there: what it printed before is not known.
        Assert.Equal(new Stay(Day(0), Day(3), IsFirst: true, 100, IsAtLeast: true, IsUnsure: false, After: Day(0), LastSeen: Day(2)), stays[0]);
        Assert.Equal(new Stay(Day(3), Day(6), IsFirst: false, 198, IsAtLeast: false, IsUnsure: false, After: Day(2), LastSeen: Day(5)), stays[1]);
        Assert.Equal(new Stay(Day(6), null, IsFirst: false, 29, IsAtLeast: false, IsUnsure: false, After: Day(5), LastSeen: Day(7)), stays[2]);
    }

    [Fact]
    public void A_level_that_hesitates_is_the_same_cartridge()
    {
        Assert.Single(StaysOf([(0, 60), (10, 50), (12, 58), (20, 49), (22, 55)]));
    }

    [Fact]
    public void A_cartridge_taken_out_for_a_moment_is_the_same()
    {
        var stay = Assert.Single(StaysOf([(0, 95), (20, 90), (20, 0), (21, 90), (40, 85)]));
        Assert.Equal(40, stay.Pages);
        // Many pages later, it had really emptied.
        Assert.Equal(2, StaysOf([(0, 98), (80, 20), (95, 100)]).Count);
        // It was put back, but not full: the same.
        Assert.Single(StaysOf([(0, 70), (80, 20), (95, 70)]));
    }

    [Fact]
    public void Pages_that_may_be_of_either_cartridge_are_not_attributed()
    {
        var stays = StaysOf([(0, 20), (1, 100), (50, 50), (100, 10), (140, 100), (170, 90), (180, 80)]);
        Assert.Equal((99, true), (stays[1].Pages!.Value, stays[1].IsAtLeast));
        Assert.Equal((40, true), (stays[2].Pages!.Value, stays[2].IsAtLeast));
        // One page among a hundred changes nothing.
        stays = StaysOf([(0, 20), (1, 100), (50, 50), (100, 10), (101, 100), (170, 90)]);
        Assert.Equal((99, false), (stays[1].Pages!.Value, stays[1].IsAtLeast));
    }

    [Fact]
    public void Pages_are_added_across_a_counter_that_starts_again()
    {
        var stays = StaysOf([(500, 20), (501, 100), (540, 80), (3, 79), (43, 60)]);
        Assert.Equal(new Stay(Day(1), null, IsFirst: false, 79, IsAtLeast: true, IsUnsure: false, After: Day(0), LastSeen: Day(4)), stays[1]);
    }

    [Fact]
    public void Many_pages_that_were_not_seen_leave_a_doubt()
    {
        Assert.True(StaysOf([(0, 100), (20, 90), (100, 70), (1100, 65)])[0].IsUnsure);
        // What was left was enough for them.
        Assert.False(StaysOf([(0, 100), (80, 90), (160, 80), (320, 60)])[0].IsUnsure);
    }

    [Fact]
    public void Without_a_counter_only_the_dates_are_told()
    {
        List<LevelReading> readings = [.. new[] { At(0, 0, 20), At(5, 9, 100) }.Select(r => r with { Counter = PageCounter.Standard })];
        var stays = CartridgeStays.Of(readings)[Black];
        Assert.Equal([null, null], stays.Select(s => s.Pages));
        Assert.Equal(Day(5), stays[1].Since);
        Assert.Null(PrintingPace.Of(readings));
    }

    [Fact]
    public void Each_cartridge_is_followed_alone()
    {
        LevelReading Both(int day, long pages, int black, int color) => At(day, pages, black) with { Levels = [new("#000000", 0, black), new("#00FFFF", 0, color)] };
        var stays = CartridgeStays.Of([Both(0, 0, 20, 50), Both(1, 1, 100, 50), Both(2, 30, 90, 45)]);
        Assert.Equal(2, stays[Black].Count);
        Assert.Equal(30, Assert.Single(stays["Ink#00FFFF:0"]).Pages);
        Assert.Empty(CartridgeStays.Of([]));
    }

    [Fact]
    public void Readings_that_teach_nothing_leave_first()
    {
        // A page a day for 600 days: the level falls by a point every six pages, and the cartridge is replaced twice.
        List<LevelReading> all = [.. Enumerable.Range(0, 600).Select(day => At(day, day, 100 - (day % 250 / 6 * 2)))];
        List<LevelReading> kept = [.. all];
        LevelCondensing.Condense(kept);
        Assert.InRange(kept.Count, 100, 300);
        Assert.Equal((all[0], all[^1]), (kept[0], kept[^1]));
        Assert.Equal(CartridgeStays.Of(all)[Black], CartridgeStays.Of(kept)[Black]);
        Assert.Equal(CartridgeYield.Of(all), CartridgeYield.Of(kept));
        Assert.Equal(PrintingPace.Of(all), PrintingPace.Of(kept));

        // A level that does not move for long leaves no gap that looks like pages that were not seen.
        kept = [.. Enumerable.Range(0, 400).Select(day => At(day, day, 80))];
        LevelCondensing.Condense(kept);
        Assert.InRange(kept.Count, 8, 12);
        Assert.False(CartridgeStays.Of(kept)[Black][0].IsUnsure);

        // A counter that starts again, or is another one, is never passed over.
        kept = [At(0, 5, 80), At(1, 9, 80), At(2, 0, 80), At(3, 4, 80), At(4, 6, 80) with { Counter = PageCounter.Standard }, At(5, 8, 80)];
        LevelCondensing.Condense(kept);
        Assert.Equal(6, kept.Count);
    }

    [Fact]
    public void A_full_ledger_keeps_its_beginning()
    {
        using TemporaryFolder folder = new();
        var (ledger, printer) = (new LevelLedger(new(folder.Root), _ => { }, most: 50), Guid.NewGuid());
        for (var day = 0; day < 300; day++) ledger.Note(printer, At(day, day, 100 - (day / 20)));
        Assert.Equal(Start, ledger.SinceOf(printer));
        Assert.Equal(299, Assert.Single(ledger.StaysOf(printer)[Black]).Pages);
        // Nothing can be left out: the oldest leave.
        for (var day = 300; day < 400; day++) ledger.Note(printer, At(day, day, day % 2 * 5));
        Assert.True(ledger.SinceOf(printer) > Start);
    }

    [Fact]
    public void The_pace_is_that_of_the_last_year()
    {
        Assert.Null(PrintingPace.Of([]));
        Assert.Null(PrintingPace.Of([At(0, 0, 90), At(29, 100, 80)]));
        Assert.Equal(40, PrintingPace.Of([At(0, 0, 90), At(61, 80, 80)])!.Value, 0);
        // A thousand pages two years ago say nothing of today.
        Assert.Equal(10, PrintingPace.Of([At(0, 0, 90), At(300, 1000, 80), At(365, 1000, 80), At(730, 1120, 70)])!.Value, 0);
        // The counter was put back to zero.
        Assert.Equal(20, PrintingPace.Of([At(0, 900, 90), At(30, 920, 80), At(31, 0, 80), At(61, 20, 70)])!.Value, 0);
    }

    private static DateTimeOffset Day(int day) => Start.AddDays(day);

    private static IReadOnlyList<Stay> StaysOf((long Pages, int Percent)[] seen) =>
        CartridgeStays.Of([.. seen.Select((s, day) => At(day, s.Pages, s.Percent))])[Black];

    private static LevelReading At(int day, long pages, int percent) =>
        new(Day(day), Day(day), pages, PageCounter.Impressions, [new("#000000", 0, percent)]);
}
