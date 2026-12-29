using PrinterApp.App.Ink;

namespace PrinterApp.App.Tests;

public sealed class PrintInkReportTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 15, 0, 0, TimeSpan.Zero);
    private static readonly InkReading Last = new(Now, Now, null, null, 1, []);

    [Fact]
    public void The_latest_print_comes_first_with_its_share_of_each_cartridge()
    {
        var report = PrintInkReport.Of([Measured(60, 1, (300, 700)), Measured(30, 4, (810, 190), (0, 0), (0, 50))], Last, true, Now);
        Assert.Equal([4L, 1L], report.Prints.Select(p => p.Pages));
        Assert.Equal([81, 0], report.Prints[0].Cartridges.Select(c => c.PagePercent));
        Assert.Equal(Now.AddMinutes(-30).ToUnixTimeMilliseconds(), report.Prints[0].At);
        Assert.Equal((false, 0), (report.IsMeasuring, report.Unmeasured));
    }

    [Fact]
    public void A_print_is_not_said_unmeasured_while_its_cleanings_go_on()
    {
        IReadOnlyList<PrintInk> prints = [Unmeasured(300), Unmeasured(5)];
        var early = PrintInkReport.Of(prints, Last, false, Now);
        Assert.Equal((true, 1), (early.IsMeasuring, early.Unmeasured));
        var settled = PrintInkReport.Of(prints, Last, true, Now);
        Assert.Equal((false, 2), (settled.IsMeasuring, settled.Unmeasured));
        // The application was closed before the end: nothing more will be known.
        var late = PrintInkReport.Of(prints, Last, false, Now.AddHours(1));
        Assert.Equal((false, 2), (late.IsMeasuring, late.Unmeasured));
    }

    [Fact]
    public void A_print_whose_counters_were_not_read_yet_is_being_measured_for_a_while_only()
    {
        bool IsMeasuring(OwnPrints print) => PrintInkReport.Of([], Last with { Prints = print }, false, Now).IsMeasuring;
        Assert.True(IsMeasuring(new(Now.AddMinutes(-2), Now.AddMinutes(-1), 1, null)));
        Assert.True(IsMeasuring(new(Now.AddMinutes(-2), null, 0, null)));
        Assert.False(IsMeasuring(new(Now.AddMinutes(-2), Now.AddMinutes(-1), 0, null)));
        Assert.False(IsMeasuring(new(Now.AddMinutes(-20), Now.AddMinutes(-16), 1, null)));
        Assert.False(IsMeasuring(new(Now.AddDays(-1), null, 0, null)));
    }

    [Fact]
    public void A_print_nobody_saw_to_its_end_is_not_waited_for()
    {
        var report = PrintInkReport.Of([Unmeasured(5) with { IsEndKnown = false }], Last, false, Now);
        Assert.Equal((false, 1), (report.IsMeasuring, report.Unmeasured));
    }

    [Fact]
    public void Nothing_is_told_without_a_share_to_tell()
    {
        var report = PrintInkReport.Of([Measured(30, 1, (0, 0))], Last, true, Now);
        Assert.Equal((0, 0), (report.Prints.Count, report.Unmeasured));
        Assert.False(PrintInkReport.Of([], null, true, Now).CountsInk);
    }

    [Fact]
    public void Only_the_last_prints_are_told()
    {
        var report = PrintInkReport.Of([Unmeasured(9000), .. Enumerable.Range(0, PrintInkReport.Most).Select(i => Measured(5000 - i, i, (1, 1)))], Last, true, Now);
        Assert.Equal((PrintInkReport.Most, 0), (report.Prints.Count, report.Unmeasured));
    }

    private static PrintInk Measured(int minutesAgo, long pages, params (long Content, long Upkeep)[] drops) =>
        new(Now.AddMinutes(-minutesAgo), pages, true, [.. drops.Select(d => new PrintDrops(["#000000"], d.Content, d.Upkeep))]);

    private static PrintInk Unmeasured(int minutesAgo) => new(Now.AddMinutes(-minutesAgo), 1, false, []);
}
