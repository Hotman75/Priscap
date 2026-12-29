using PrinterApp.App.Ink;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Tests;

public sealed class PrintInkMeterTests
{
    private static readonly DateTimeOffset Start = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>At rest since long before the print, which is over at minute one.</summary>
    private static readonly InkReading Rest = At(-60, 10, 1000, 100, until: 0, printedAt: -120) with { Prints = Asked(1) };

    [Fact]
    public void The_cleaning_that_follows_a_print_is_told_apart_from_its_content()
    {
        var print = Assert.Single(PrintInkMeter.Of([Rest with { Prints = Asked(3) }, At(1, 13, 5742, 842), At(6, 13, 5830, 930, until: 11)]));
        Assert.True(print.IsMeasured);
        Assert.Equal((3, Start.AddMinutes(0.9)), (print.Pages, print.At));
        var cartridge = Assert.Single(print.Cartridges);
        Assert.Equal((4000, 830), (cartridge.Content, cartridge.Upkeep));
    }

    [Fact]
    public void Nothing_is_measured_before_the_counters_stop_moving()
    {
        AssertUnmeasured(Rest, At(1, 11, 5742, 842));
        AssertUnmeasured(Rest, At(1, 11, 5742, 842, until: 6));
        AssertUnmeasured(Rest, At(1, 11, 5742, 842), At(6, 11, 5800, 900), At(11, 11, 5830, 930));
        // Read once more, they had stopped.
        Assert.True(Assert.Single(PrintInkMeter.Of([Rest, At(1, 11, 5742, 842), At(6, 11, 5800, 900), At(11, 11, 5830, 930, until: 15)])).IsMeasured);
    }

    [Fact]
    public void What_the_print_before_may_still_use_is_not_put_on_the_next_one()
    {
        var prints = PrintInkMeter.Of([Rest, At(1, 11, 5000, 800, until: 3) with { Prints = Asked(1, 3.5, 4) }, At(4, 12, 9000, 1500, until: 14, printedAt: 4)]).ToList();
        Assert.Equal([false, false], prints.Select(p => p.IsMeasured));
        prints = [.. PrintInkMeter.Of([Rest, At(1, 11, 5000, 800, until: 11) with { Prints = Asked(1, 11.5, 12) }, At(12, 12, 9000, 1500, until: 23, printedAt: 12)])];
        Assert.Equal([true, true], prints.Select(p => p.IsMeasured));
        Assert.Equal([700, 700], prints.Select(p => p.Cartridges[0].Upkeep));
    }

    [Fact]
    public void A_cleaning_that_comes_later_is_not_of_the_print()
    {
        var print = Assert.Single(PrintInkMeter.Of([Rest, At(1, 11, 5000, 800, until: 20), At(90, 11, 9000, 4800)]));
        Assert.Equal(700, print.Cartridges[0].Upkeep);
    }

    [Fact]
    public void A_print_with_another_reason_to_use_ink_is_not_measured()
    {
        var after = At(1, 11, 5000, 800, until: 11);
        AssertUnmeasured(Rest, after with { Drops = [after.Drops[0] with { Cartridges = 2 }] });
        AssertUnmeasured(Rest, after with { Drops = [after.Drops[0] with { LowInk = 2 }] });
        AssertUnmeasured(Rest, after with { OnSince = Start.AddMinutes(0.5) });
        AssertUnmeasured(Rest with { InterruptedAt = Start.AddMinutes(0.9) }, after);
        // Its counters were reset.
        AssertUnmeasured(Rest, after with { Drops = [after.Drops[0] with { Total = 10, Upkeep = 5 }] });
    }

    [Fact]
    public void A_change_that_no_drop_shows_leaves_a_print_unmeasured()
    {
        var (after, later) = (At(1, 11, 5000, 800, until: 4), At(6, 11, 5830, 930, until: 11));
        Assert.True(Assert.Single(PrintInkMeter.Of([Rest, after, later])).IsMeasured);
        // Turned off and on, or it does not say since when it is on.
        var on = Start.AddMinutes(4.5);
        AssertUnmeasured(Rest, after, after with { Since = Start.AddMinutes(5), Until = Start.AddMinutes(5), OnSince = on }, later with { OnSince = on });
        AssertUnmeasured(Rest, after, later with { OnSince = on });
        AssertUnmeasured(Rest, after with { OnSince = null }, later);
        // A new cartridge, or the first sign of low ink.
        AssertUnmeasured(Rest, after, after with { Since = Start.AddMinutes(5), Until = Start.AddMinutes(14), Drops = [after.Drops[0] with { Cartridges = 2 }] });
        AssertUnmeasured(Rest, after, after with { Since = Start.AddMinutes(5), Until = Start.AddMinutes(14), Drops = [after.Drops[0] with { LowInk = 2 }] });
    }

    [Fact]
    public void Only_a_print_seen_whole_is_measured()
    {
        var after = At(1, 11, 5000, 800, until: 11);
        // The counters were read too long before it.
        AssertUnmeasured(Rest with { Prints = Asked(1, 30, 31) }, after with { Since = Start.AddMinutes(31), Until = Start.AddMinutes(45), PrintedAt = Start.AddMinutes(31) });
        // Somebody else printed too.
        AssertUnmeasured(Rest, after with { Pages = 12 });
        // Nobody looked for long after it.
        AssertUnmeasured(Rest, At(50, 11, 5000, 4000, until: 60));
        // Another print of this application, that moved nothing yet, had just been given up.
        AssertUnmeasured(Rest with { Prints = Asked(1) with { After = Start.AddMinutes(-1) } }, after);
        // The application was closed before its end, or an earlier version wrote this.
        AssertUnmeasured(Rest with { Prints = new(Start.AddMinutes(0.1), null, 1) }, after);
        AssertUnmeasured(Rest with { Prints = null }, after);
        // Known for a moment only: another computer may have printed just before.
        AssertUnmeasured(Rest with { Since = Start.AddMinutes(-2) }, after);
        // More upkeep than ink.
        AssertUnmeasured(Rest, At(1, 11, 1100, 800, until: 11));
    }

    [Fact]
    public void What_comes_once_a_print_is_settled_does_not_undo_its_measure()
    {
        var after = At(1, 11, 5000, 800, until: 11);
        var changed = after with { Since = Start.AddMinutes(13), Until = Start.AddMinutes(13), Drops = [after.Drops[0] with { Cartridges = 2 }] };
        Assert.True(Assert.Single(PrintInkMeter.Of([Rest, after, changed])).IsMeasured);
    }

    [Fact]
    public void A_first_reading_that_comes_late_still_measures_the_print()
    {
        Assert.True(Assert.Single(PrintInkMeter.Of([Rest, At(5.5, 11, 5830, 930, until: 10.5)])).IsMeasured);
    }

    [Fact]
    public void Neither_the_pages_of_another_computer_nor_a_print_without_a_page_are_told()
    {
        Assert.Empty(PrintInkMeter.Of([Rest, At(1, 11, 5000, 800, until: 11, printedAt: -120)]));
        Assert.Empty(PrintInkMeter.Of([Rest, At(1, 10, 5000, 800, until: 11)]));
        Assert.Empty(PrintInkMeter.Of([]));
    }

    [Fact]
    public void Each_cartridge_is_told_even_one_that_only_cleaned_itself()
    {
        InkReading With(InkReading reading, long total, long upkeep) => reading with { Drops = [reading.Drops[0], new(["#00FFFF"], total, upkeep, 1, 1)] };
        var print = Assert.Single(PrintInkMeter.Of([With(Rest, 500, 50), With(At(1, 11, 5000, 800, until: 11), 3170, 2720)]));
        Assert.Equal([(3300, 700), (0, 2670)], print.Cartridges.Select(c => (c.Content, c.Upkeep)));
    }

    private static void AssertUnmeasured(params InkReading[] readings)
    {
        var print = Assert.Single(PrintInkMeter.Of(readings));
        Assert.False(print.IsMeasured);
        Assert.Empty(print.Cartridges);
    }

    private static OwnPrints Asked(long pages, double begun = 0.1, double ended = 0.9) => new(Start.AddMinutes(begun), Start.AddMinutes(ended), pages);

    /// <summary>All in minutes. The application printed until minute 0.9, unless told.</summary>
    private static InkReading At(double minutes, long pages, long total, long upkeep, double? until = null, double printedAt = 0.9) =>
        new(Start.AddMinutes(minutes), Start.AddMinutes(until ?? minutes), Start.AddDays(-9), Start.AddMinutes(printedAt), pages,
            [new CartridgeDrops(["#000000"], total, upkeep, 1, 1)]);
}
