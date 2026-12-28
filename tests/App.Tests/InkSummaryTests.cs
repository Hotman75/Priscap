using PrinterApp.App.Ink;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Tests;

public sealed class InkSummaryTests
{
    private static readonly DateTimeOffset Start = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly List<InkReading> _readings = [];
    private DateTimeOffset _now = Start, _printed = Start, _on = Start.AddDays(-9);
    private long _pages = 100, _upkeep = 1000, _printing;

    public InkSummaryTests() => Read();

    [Fact]
    public void Nothing_is_told_before_enough_days()
    {
        Assert.Equal((0, 30), Days(InkSummary.Of([]).ToWatch(null)));
        for (var i = 0; i < 5; i++) Print(afterDays: 2, upkeep: 100);
        var watch = InkSummary.Of(_readings).ToWatch(7);
        Assert.Equal((10, 20), Days(watch));
        Assert.Equal((5, 7), (watch.Pages, watch.ReminderDays));
        Assert.Empty(watch.Causes);
        Assert.Null(watch.Tip);
    }

    [Fact]
    public void Long_rests_that_cost_are_the_advice_with_their_length()
    {
        Month(rest: 4, afterRest: 100, ordinary: 0, times: 3);
        Month(rest: 10, afterRest: 900, ordinary: 100, times: 3);
        var watch = InkSummary.Of(_readings).ToWatch(null);
        Assert.Equal(0, watch.DaysLeft);
        Assert.Equal([new(InkCause.PrintAfterRest, 91), new(InkCause.Print, 9)], watch.Causes);
        Assert.Equal(new InkTip(InkCause.PrintAfterRest, 82, 4), watch.Tip);
    }

    [Fact]
    public void Rests_that_cost_the_same_whatever_their_length_give_no_advice()
    {
        Month(rest: 4, afterRest: 900, ordinary: 10, times: 4);
        Month(rest: 10, afterRest: 900, ordinary: 10, times: 4);
        Assert.Null(InkSummary.Of(_readings).Tip);
    }

    [Fact]
    public void Rests_that_cost_nothing_count_among_the_others()
    {
        Month(rest: 4, afterRest: 0, ordinary: 0, times: 3);
        Month(rest: 10, afterRest: 900, ordinary: 100, times: 3);
        Assert.Equal(new InkTip(InkCause.PrintAfterRest, 90, 4), InkSummary.Of(_readings).Tip);
    }

    [Fact]
    public void Long_rests_that_seldom_cost_are_not_blamed()
    {
        Month(rest: 4, afterRest: 100, ordinary: 0, times: 3);
        Month(rest: 10, afterRest: 900, ordinary: 0, times: 3);
        Month(rest: 10, afterRest: 0, ordinary: 0, times: 9);
        Assert.Null(InkSummary.Of(_readings).Tip);
    }

    [Fact]
    public void Without_any_cleaning_there_is_nothing_to_advise()
    {
        Month(rest: 4, afterRest: 0, ordinary: 0);
        var summary = InkSummary.Of(_readings);
        Assert.Empty(summary.Causes);
        Assert.Null(summary.Tip);
    }

    [Fact]
    public void A_habit_that_was_never_changed_proves_nothing()
    {
        Month(rest: 7, afterRest: 900, ordinary: 10);
        Assert.Null(InkSummary.Of(_readings).Tip);
    }

    [Fact]
    public void A_rest_of_a_day_or_two_is_not_worth_a_page()
    {
        Month(rest: 1, afterRest: 1, ordinary: 0, times: 8);
        Month(rest: 2, afterRest: 900, ordinary: 10, times: 16);
        Assert.Null(InkSummary.Of(_readings).Tip);
    }

    [Fact]
    public void Being_turned_on_is_the_advice_when_it_costs_the_most()
    {
        for (var i = 0; i < 8; i++)
        {
            _now += TimeSpan.FromDays(5);
            _on = _now - TimeSpan.FromHours(1);
            _upkeep += 500;
            Read();
        }
        Assert.Equal(new InkTip(InkCause.TurnedOn, 100, null), InkSummary.Of(_readings).Tip);
    }

    [Fact]
    public void What_was_seen_only_once_gives_no_advice()
    {
        Print(afterDays: 40, upkeep: 9000);
        var summary = InkSummary.Of(_readings);
        Assert.Equal([new(InkCause.PrintAfterRest, 100)], summary.Causes);
        Assert.Null(summary.Tip);
    }

    [Fact]
    public void What_is_not_known_comes_last_and_what_follows_a_print_belongs_to_it()
    {
        Print(afterDays: 2, upkeep: 100);
        _now += TimeSpan.FromMinutes(5);
        _upkeep += 100;
        Read();
        // Another computer printed, long after the last reading.
        _now += TimeSpan.FromDays(3);
        (_pages, _upkeep) = (_pages + 1, _upkeep + 800);
        Read();
        Assert.Equal([new(InkCause.PrintAfterRest, 20), new(InkCause.Unseen, 80)], InkSummary.Of(_readings).Causes);
        Assert.Single(InkCauses.Of(_readings).Where(s => s.Cause == InkCause.PrintAfterRest).Select(s => s.Event).Distinct());
    }

    private static (int, int) Days(InkWatch watch) => (watch.Days, watch.DaysLeft);

    private void Month(int rest, long afterRest, long ordinary, int times = 6)
    {
        for (var i = 0; i < times; i++)
        {
            Print(rest, afterRest);
            Print(afterDays: 0, ordinary);
        }
    }

    /// <summary>The counters are read just before a print and just after.</summary>
    private void Print(int afterDays, long upkeep)
    {
        _now += TimeSpan.FromDays(afterDays) + TimeSpan.FromHours(1);
        _readings[^1] = _readings[^1] with { Until = _now };
        _now += TimeSpan.FromMinutes(1);
        (_printed, _pages, _upkeep, _printing) = (_now, _pages + 1, _upkeep + upkeep, _printing + 50);
        Read();
    }

    private void Read() => _readings.Add(new(_now, _now, _on, _printed, _pages, [new CartridgeDrops(["#000000"], 5000 + _printing + _upkeep, _upkeep, 1, 1)]));
}
