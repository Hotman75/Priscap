using PrinterApp.App.Ink;
using PrinterApp.Bridge.Contract;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class InkLedgerTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly SetClock _clock = new();
    private readonly Guid _printer = Guid.NewGuid();

    [Fact]
    public void Counters_are_kept_from_one_start_to_the_next()
    {
        var ledger = Open();
        ledger.Note(_printer, Reading(10, 5));
        _clock.Now += TimeSpan.FromHours(3);
        ledger.Note(_printer, Reading(10, 5));
        Assert.Empty(ledger.SpendingOf(_printer));

        ledger = Open();
        _clock.Now += TimeSpan.FromHours(3);
        ledger.Note(_printer, Reading(10, 25));
        var spent = Assert.Single(ledger.SpendingOf(_printer));
        Assert.Equal((InkCause.Alone, 20), (spent.Cause, spent.Upkeep));
    }

    [Fact]
    public void A_print_after_a_rest_is_seen_as_such_when_it_is_noted_while_it_goes_on()
    {
        var ledger = Open();
        ledger.Note(_printer, Reading(10, 5));
        _clock.Now += TimeSpan.FromDays(10);
        ledger.Note(_printer, Reading(10, 5));
        _clock.Now += TimeSpan.FromSeconds(5);
        ledger.NotePrint(_printer, _clock.Now);
        _clock.Now += TimeSpan.FromMinutes(1);
        ledger.NotePrint(_printer, _clock.Now);
        ledger.Note(_printer, Reading(11, 905));
        Assert.Equal(InkCause.PrintAfterRest, Assert.Single(ledger.SpendingOf(_printer)).Cause);
    }

    [Fact]
    public void An_interrupted_print_is_kept_from_one_start_to_the_next_and_does_not_mark_the_following_one()
    {
        var ledger = Open();
        ledger.NotePrint(_printer, _clock.Now);
        ledger.Note(_printer, Reading(10, 5) with { PrintedAt = _clock.Now });
        ledger.NotePrint(_printer, _clock.Now += TimeSpan.FromMinutes(1), PrintEnding.Interrupted);
        ledger = Open();
        _clock.Now += TimeSpan.FromSeconds(5);
        ledger.Note(_printer, Reading(11, 905));
        Assert.Equal(InkCause.Interrupted, Assert.Single(ledger.SpendingOf(_printer)).Cause);

        ledger.Note(_printer, Reading(11, 905) with { Until = _clock.Now += TimeSpan.FromHours(2) });
        ledger.NotePrint(_printer, _clock.Now += TimeSpan.FromMinutes(1));
        ledger.Note(_printer, Reading(12, 1000));
        Assert.Equal([InkCause.Interrupted, InkCause.Print], ledger.SpendingOf(_printer).Select(s => s.Cause));
    }

    [Theory]
    [InlineData(10, 5)]
    [InlineData(10, 400)]
    public void A_page_counted_late_still_belongs_to_the_interrupted_print(long pagesFirst, long upkeepFirst)
    {
        var ledger = Open();
        ledger.NotePrint(_printer, _clock.Now);
        ledger.Note(_printer, Reading(10, 5) with { PrintedAt = _clock.Now });
        ledger.NotePrint(_printer, _clock.Now += TimeSpan.FromMinutes(1), PrintEnding.Interrupted);
        _clock.Now += TimeSpan.FromSeconds(5);
        ledger.Note(_printer, Reading(pagesFirst, upkeepFirst));
        _clock.Now += TimeSpan.FromMinutes(1);
        ledger.Note(_printer, Reading(11, 905));
        var spent = ledger.SpendingOf(_printer);
        Assert.Equal(900, spent.Sum(s => s.Upkeep));
        Assert.All(spent, s => Assert.Equal(InkCause.Interrupted, s.Cause));
    }

    [Fact]
    public void An_interrupted_print_and_the_next_one_are_not_told_apart_without_a_reading_between()
    {
        var ledger = Open();
        ledger.Note(_printer, Reading(10, 5) with { PrintedAt = _clock.Now });
        ledger.NotePrint(_printer, _clock.Now += TimeSpan.FromMinutes(1), PrintEnding.Interrupted);
        ledger.NotePrint(_printer, _clock.Now += TimeSpan.FromMinutes(1));
        _clock.Now += TimeSpan.FromMinutes(1);
        ledger.Note(_printer, Reading(12, 905));
        Assert.Equal(InkCause.Unseen, Assert.Single(ledger.SpendingOf(_printer)).Cause);
    }

    [Fact]
    public void A_print_that_nobody_saw_to_its_end_explains_nothing()
    {
        var ledger = Open();
        ledger.Note(_printer, Reading(10, 5) with { PrintedAt = _clock.Now });
        ledger.NotePrint(_printer, _clock.Now += TimeSpan.FromMinutes(1), PrintEnding.Unclear);
        _clock.Now += TimeSpan.FromMinutes(1);
        ledger.Note(_printer, Reading(11, 905));
        Assert.Equal(InkCause.Unseen, Assert.Single(ledger.SpendingOf(_printer)).Cause);
    }

    [Theory]
    [InlineData(2, InkCause.Unseen)]
    [InlineData(30, InkCause.Print)]
    public void A_print_soon_after_an_interrupted_one_may_be_mixed_with_what_followed_it(int minutes, InkCause expected)
    {
        var ledger = Open();
        ledger.Note(_printer, Reading(10, 5) with { PrintedAt = _clock.Now });
        ledger.NotePrint(_printer, _clock.Now += TimeSpan.FromMinutes(1), PrintEnding.Interrupted);
        ledger.Note(_printer, Reading(10, 5));
        _clock.Now += TimeSpan.FromMinutes(minutes);
        ledger.Note(_printer, Reading(10, 5));
        ledger.NotePrint(_printer, _clock.Now += TimeSpan.FromMinutes(1), PrintEnding.Regular);
        _clock.Now += TimeSpan.FromMinutes(1);
        ledger.Note(_printer, Reading(12, 905));
        Assert.Equal(expected, Assert.Single(ledger.SpendingOf(_printer)).Cause);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(400)]
    public void After_a_rest_a_page_counted_late_is_not_told_apart_either(long upkeepFirst)
    {
        var ledger = Open();
        ledger.Note(_printer, Reading(10, 5) with { PrintedAt = _clock.Now });
        _clock.Now += TimeSpan.FromDays(2);
        ledger.Note(_printer, Reading(10, 5));
        ledger.NotePrint(_printer, _clock.Now += TimeSpan.FromMinutes(1), PrintEnding.Interrupted);
        _clock.Now += TimeSpan.FromSeconds(5);
        ledger.Note(_printer, Reading(10, upkeepFirst));
        _clock.Now += TimeSpan.FromMinutes(5);
        ledger.Note(_printer, Reading(11, 905));
        Assert.All(ledger.SpendingOf(_printer), s => Assert.Equal(InkCause.Unseen, s.Cause));
    }

    [Fact]
    public void A_reading_that_comes_late_is_not_counted_twice()
    {
        var ledger = Open();
        ledger.Note(_printer, Reading(10, 5));
        var late = Reading(10, 15);
        _clock.Now += TimeSpan.FromSeconds(4);
        ledger.Note(_printer, Reading(10, 25));
        ledger.Note(_printer, late);
        _clock.Now += TimeSpan.FromSeconds(4);
        ledger.Note(_printer, Reading(10, 25));
        Assert.Equal(20, ledger.SpendingOf(_printer).Sum(s => s.Upkeep));
    }

    [Fact]
    public void What_happens_later_does_not_change_a_cause_already_told()
    {
        var ledger = Open();
        ledger.Note(_printer, Reading(10, 5));
        _clock.Now += TimeSpan.FromHours(3);
        ledger.Note(_printer, Reading(10, 5));
        _clock.Now += TimeSpan.FromHours(3);
        ledger.Note(_printer, Reading(10, 25));
        _clock.Now += TimeSpan.FromDays(2);
        // Turned on again, and a print without a page: the counters are the same.
        ledger.NotePrint(_printer, _clock.Now);
        ledger.Note(_printer, Reading(10, 25) with { OnSince = _clock.Now });
        Assert.Equal(InkCause.Alone, Assert.Single(ledger.SpendingOf(_printer)).Cause);
    }

    [Fact]
    public void A_print_cut_by_the_end_of_the_application_is_not_taken_for_the_printer_alone()
    {
        var ledger = Open();
        ledger.Note(_printer, Reading(10, 5));
        ledger.NotePrint(_printer, _clock.Now += TimeSpan.FromSeconds(5));

        ledger = Open();
        _clock.Now += TimeSpan.FromHours(5);
        ledger.Note(_printer, Reading(10, 25));
        Assert.Equal(InkCause.Unseen, Assert.Single(ledger.SpendingOf(_printer)).Cause);
    }

    [Fact]
    public void Nothing_that_names_the_printer_is_written()
    {
        Open().Note(_printer, Reading(10, 5));
        Assert.DoesNotContain("name", File.ReadAllText(LedgerPath), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_removed_printer_is_forgotten()
    {
        var ledger = Open();
        ledger.Note(_printer, Reading(10, 5));
        ledger.KeepOnly([]);
        ledger.Note(_printer, Reading(10, 25));
        Assert.Empty(ledger.SpendingOf(_printer));
    }

    [Fact]
    public void A_file_locked_at_the_start_is_not_lost()
    {
        Open().Note(_printer, Reading(10, 5));
        InkLedger ledger;
        using (File.Open(LedgerPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) ledger = Open();
        _clock.Now += TimeSpan.FromHours(1);
        ledger.Note(_printer, Reading(10, 25));
        Assert.Single(Open().SpendingOf(_printer));
    }

    [Fact]
    public void The_oldest_readings_leave_first()
    {
        var ledger = new InkLedger(new DataFolder(_folder.Root), _ => { }, most: 3);
        for (var i = 1; i <= 5; i++)
        {
            ledger.Note(_printer, Reading(10, i));
            _clock.Now += TimeSpan.FromHours(1);
        }
        Assert.Equal(2, ledger.SpendingOf(_printer).Count);
    }

    [Fact]
    public async Task Counters_are_read_three_times_after_a_print()
    {
        var count = 0;
        await Watch(TimeSpan.Zero, () => count++).FollowAsync(_printer, TestContext.Current.CancellationToken);
        Assert.Equal(3, count);
    }

    [Fact]
    public async Task A_new_print_ends_the_reading_of_the_one_before()
    {
        var watch = Watch(TimeSpan.FromMinutes(5), () => { });
        var first = watch.FollowAsync(_printer, TestContext.Current.CancellationToken);
        var second = watch.FollowAsync(_printer, TestContext.Current.CancellationToken);
        await first.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.False(second.IsCompleted);
        watch.Stop(_printer);
        await second.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    public void Dispose() => _folder.Dispose();

    private InkLedger Open() => new(new DataFolder(_folder.Root), _ => { });

    private string LedgerPath => Path.Combine(_folder.Root, "ink-ledger.json");

    private InkReading Reading(long pages, long upkeep) =>
        new(_clock.Now, _clock.Now, _clock.Now.AddDays(-9), null, pages, [new(["#000000"], 1000 + upkeep, upkeep, 1, 1)]);

    private static PrintInkWatch Watch(TimeSpan step, Action read) => new((_, _) =>
    {
        read();
        return Task.CompletedTask;
    }, step);
}
