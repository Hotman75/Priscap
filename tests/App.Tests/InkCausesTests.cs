using PrinterApp.App.Ink;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Tests;

public sealed class InkCausesTests
{
    private static readonly DateTimeOffset Start = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Ink_used_without_a_page_was_used_by_the_printer_alone() =>
        Assert.Equal([InkCause.Alone], Causes(At(-1, 10, until: 0), At(5, 10, upkeep: 50)));

    [Fact]
    public void What_came_just_before_the_first_reading_is_not_known() =>
        Assert.Equal([InkCause.Unseen], Causes(At(0, 10), At(5, 10, upkeep: 50)));

    [Fact]
    public void A_printer_turned_on_since_says_why()
    {
        Assert.Equal([InkCause.TurnedOn], Causes(At(-1, 10, until: 0), At(5, 10, upkeep: 50, onSince: 4)));
        // Read while it was still getting ready.
        Assert.Equal([InkCause.TurnedOn, InkCause.TurnedOn], Causes(At(-1, 10, until: 0), At(5, 10, upkeep: 50, onSince: 4.95), At(5.1, 10, upkeep: 60, onSince: 4.95)));
        Assert.Single(InkCauses.Of([At(-1, 10, until: 0), At(5, 10, upkeep: 50, onSince: 4.95), At(5.1, 10, upkeep: 60, onSince: 4.95)]).Select(s => s.Event).Distinct());
        Assert.Equal([InkCause.Unseen], Causes(At(-1, 10, until: 0), At(5, 10, upkeep: 50, saysOn: false)));
        // On for hours before anybody looked.
        Assert.Equal([InkCause.Unseen], Causes(At(-1, 10, until: 0), At(50, 10, upkeep: 50, onSince: 4)));
    }

    [Fact]
    public void What_comes_some_minutes_after_a_print_belongs_to_it()
    {
        Assert.Equal([InkCause.Print, InkCause.Print, InkCause.Alone], Causes(At(-1, 10, until: 0), At(0.1, 11, upkeep: 7), At(0.2, 11, upkeep: 8, until: 0.5), At(3, 11, upkeep: 9)));
        // Nobody read the counters while it was looking after its head.
        Assert.Equal([InkCause.Print, InkCause.Unseen], Causes(At(-1, 10, until: 0), At(0.1, 11, upkeep: 7), At(3, 11, upkeep: 9)));
    }

    [Fact]
    public void The_first_print_after_a_day_is_told_apart()
    {
        Assert.Equal([InkCause.Print, InkCause.PrintAfterRest, InkCause.PrintAfterRest],
            Causes(At(-1, 10, until: 0), At(0.1, 11, upkeep: 7, until: 30), At(30.1, 12, upkeep: 90), At(30.2, 12, upkeep: 95)));
        // Cleaning meanwhile does not end the rest.
        Assert.Equal([InkCause.Alone, InkCause.PrintAfterRest], Causes(At(-1, 10, until: 0), At(40, 10, upkeep: 7, until: 41), At(41.1, 11, upkeep: 90)));
    }

    [Fact]
    public void A_print_without_a_page_is_still_a_print() =>
        Assert.Equal([InkCause.Print], Causes(At(-1, 10, until: 0), At(0.1, 10, upkeep: 50, printedAt: 0.05)));

    [Fact]
    public void Prints_that_nobody_followed_explain_nothing()
    {
        Assert.Equal([InkCause.Unseen], Causes(At(-1, 10, until: 0), At(2, 11, upkeep: 50, cartridges: 2)));
        Assert.Equal([InkCause.Unseen], Causes(At(-1, 10, until: 0), At(0.5, 11, upkeep: 50, onSince: 0.2)));
        // The clock was put back.
        Assert.Equal([InkCause.Unseen], Causes(At(9, 10), At(5, 10, upkeep: 50)));
        // How long it rested before is not known.
        Assert.Equal([InkCause.Unseen], Causes(At(-1, 10, until: 0) with { PrintedAt = null }, At(0.1, 11, upkeep: 50)));
    }

    [Fact]
    public void A_print_that_stopped_on_the_way_is_told_apart()
    {
        var before = At(-1, 10, until: 0) with { InterruptedAt = Start.AddHours(0.05) };
        Assert.Equal([InkCause.Interrupted, InkCause.Interrupted], Causes(before, At(0.1, 11, upkeep: 50), At(0.2, 11, upkeep: 60)));
        // The next one went well.
        Assert.Equal([InkCause.Print], Causes(before with { Until = Start.AddHours(1) }, At(1.1, 11, upkeep: 50)));
        // After a long rest too: both may have played.
        Assert.Equal([InkCause.Unseen], Causes(At(-1, 10, until: 48) with { InterruptedAt = Start.AddHours(48.05) }, At(48.1, 11, upkeep: 50)));
    }

    [Fact]
    public void A_cartridge_changed_or_almost_empty_comes_first()
    {
        Assert.Equal([InkCause.NewCartridge], Causes(At(-1, 10, until: 0), At(0.1, 11, upkeep: 50, cartridges: 2, lowInk: 9)));
        Assert.Equal([InkCause.LowInk], Causes(At(-1, 10, until: 0), At(0.1, 11, upkeep: 50, lowInk: 9)));
        Assert.Equal([InkCause.Print], Causes(At(-1, 10, until: 0, lowInk: null), At(0.1, 11, upkeep: 50, lowInk: 9)));
    }

    [Fact]
    public void Counters_that_go_back_or_belong_to_others_are_not_compared()
    {
        Assert.Empty(Causes(At(-1, 10, until: 0, upkeep: 50), At(1, 0, upkeep: 0)));
        Assert.Empty(InkCauses.Of([At(-1, 10, until: 0), At(1, 10, upkeep: 50) with { Drops = [new(["#00FFFF"], 1000, 500, 1, 1)] }]));
    }

    [Fact]
    public void Only_the_difference_is_counted()
    {
        var spent = Assert.Single(InkCauses.Of([At(-1, 10, until: 0, upkeep: 20), At(1, 10, upkeep: 50)]));
        Assert.Equal((30, 30, Start.AddHours(1)), (spent.Upkeep, spent.Total, spent.At));
    }

    private static IEnumerable<InkCause> Causes(params InkReading[] readings) => InkCauses.Of(readings).Select(s => s.Cause);

    /// <summary>All in hours. The last print of the application is at minus two, unless told.</summary>
    private static InkReading At(double hours, long pages, long upkeep = 1, double onSince = -200, double? until = null, long cartridges = 1, long? lowInk = 1, double printedAt = -2, bool saysOn = true) =>
        new(Start.AddHours(hours), Start.AddHours(until ?? hours), saysOn ? Start.AddHours(onSince) : null, Start.AddHours(printedAt), pages,
            [new CartridgeDrops(["#000000"], 1000 + upkeep, upkeep, lowInk, cartridges)]);
}
