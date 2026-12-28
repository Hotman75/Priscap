using PrinterApp.App.Ink;
using PrinterApp.App.Printing;
using PrinterApp.Bridge.Contract;
using PrinterApp.Printing.Jobs;

namespace PrinterApp.App.Tests;

public sealed class PrintInterruptionTests
{
    [Theory]
    [InlineData("Regular", PrintStage.Completed, PrintPhase.Waiting, PrintPhase.Printing)]
    [InlineData("Interrupted", PrintStage.Completed, PrintPhase.Printing, PrintPhase.Stopped)]
    [InlineData("Interrupted", PrintStage.Completed, PrintPhase.Printing, PrintPhase.Stopped, PrintPhase.Printing)]
    [InlineData("Regular", PrintStage.Completed, PrintPhase.Stopped, PrintPhase.Printing)]
    [InlineData("Interrupted", PrintStage.Canceled, PrintPhase.Waiting, PrintPhase.Printing)]
    [InlineData("Interrupted", PrintStage.Aborted, PrintPhase.Waiting, PrintPhase.Printing)]
    [InlineData("Regular", PrintStage.Canceled, PrintPhase.Sending, PrintPhase.Waiting)]
    [InlineData("Unclear", PrintStage.Unknown, PrintPhase.Waiting, PrintPhase.Printing)]
    [InlineData("Interrupted", PrintStage.Unknown, PrintPhase.Printing, PrintPhase.Stopped)]
    public void Only_a_print_that_had_begun_is_interrupted(string ending, PrintStage end, params PrintPhase[] phases) =>
        Assert.Equal(ending, Follow([.. phases.Select(At)]).EndingOf(Over(end)).ToString());

    [Fact]
    public void Pages_that_came_out_tell_more_than_the_end()
    {
        Assert.Equal(PrintEnding.Interrupted, new PrintInterruption().EndingOf(Over(PrintStage.Canceled) with { Printed = 1 }));
        // Forgotten by the printer once all was printed.
        Assert.Equal(PrintEnding.Regular, Follow(At(PrintPhase.Printing)).EndingOf(Over(PrintStage.Unknown) with { Printed = 3 }));
    }

    [Fact]
    public void A_page_may_be_on_its_way_while_the_others_are_still_leaving() =>
        Assert.Equal(PrintEnding.Interrupted, Follow(At(PrintPhase.Sending) with { IsRunning = true }, At(PrintPhase.Canceling)).EndingOf(Over(PrintStage.Canceled)));

    [Theory]
    [InlineData(0, false, "Regular")]
    [InlineData(2, false, "Unclear")]
    [InlineData(2, true, "Regular")]
    public void Pages_sent_to_a_printer_that_says_nothing_may_be_on_paper(int sent, bool isKnown, string ending) =>
        Assert.Equal(ending, Follow(At(PrintPhase.Sending) with { IsJobKnown = isKnown }).EndingOf(Over(PrintStage.Canceled) with { Sent = sent }).ToString());

    [Fact]
    public void No_paper_before_the_first_page_interrupts_nothing()
    {
        var noPaper = At(PrintPhase.Stopped) with { WaitsForPaper = true };
        var whole = Over(PrintStage.Completed) with { Printed = 3 };
        // Its reason is not always told at once.
        Assert.Equal(PrintEnding.Regular, Follow(At(PrintPhase.Printing), At(PrintPhase.Stopped), noPaper, At(PrintPhase.Printing)).EndingOf(whole));
        Assert.Equal(PrintEnding.Regular, Follow(At(PrintPhase.Printing), noPaper, At(PrintPhase.Canceling)).EndingOf(Over(PrintStage.Canceled)));
        Assert.Equal(PrintEnding.Interrupted, Follow(At(PrintPhase.Printing), noPaper with { Printed = 1 }).EndingOf(whole));
        // A printer that counts no page: it may have been in the middle.
        Assert.Equal(PrintEnding.Unclear, Follow(At(PrintPhase.Printing), noPaper, At(PrintPhase.Printing)).EndingOf(Over(PrintStage.Completed)));
    }

    [Fact]
    public void A_jam_is_not_forgotten_when_paper_runs_out_next() =>
        Assert.Equal(PrintEnding.Interrupted, Follow(At(PrintPhase.Printing), At(PrintPhase.Stopped), At(PrintPhase.Printing), At(PrintPhase.Stopped) with { WaitsForPaper = true })
            .EndingOf(Over(PrintStage.Completed) with { Printed = 3 }));

    [Theory]
    [InlineData(PrintFailure.DocumentUnreadable, "Interrupted")]
    [InlineData(PrintFailure.ContactLost, "Unclear")]
    public void A_failure_on_the_way_counts_unless_the_printer_may_go_on(PrintFailure failure, string ending) =>
        Assert.Equal(ending, Follow(At(PrintPhase.Printing)).EndingOf(Over(PrintStage.Failed) with { Failure = failure }).ToString());

    private static PrintInterruption Follow(params PrintProgress[] all)
    {
        var interruption = new PrintInterruption();
        foreach (var each in all) interruption.Follow(each);
        return interruption;
    }

    private static PrintProgress At(PrintPhase phase) => new(phase, 0, 3, 0, 3, []) { IsRunning = phase == PrintPhase.Printing };

    private static PrintRun Over(PrintStage stage) => new("run", "document", "printer", "Printer", stage, 0, 0, 0, 3, 3, false, null, null, []);
}
