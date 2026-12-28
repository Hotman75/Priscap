using PrinterApp.App.Printers;

namespace PrinterApp.App.Tests;

public class ExaminationPlanTests
{
    private readonly Clock _clock = new();
    private readonly Guid _printer = Guid.NewGuid();

    [Fact]
    public void A_printer_that_tells_nothing_is_not_asked_each_time()
    {
        var plan = new ExaminationPlan(_clock);
        Assert.True(plan.TryBegin(_printer));
        Assert.False(plan.TryBegin(_printer));
        Assert.True(plan.TryBegin(Guid.NewGuid()));
        _clock.Now += TimeSpan.FromMinutes(10);
        Assert.True(plan.TryBegin(_printer));
        Assert.False(plan.TryBegin(_printer));
    }

    [Fact]
    public void A_printer_that_was_off_is_asked_as_soon_as_it_is_back()
    {
        var plan = new ExaminationPlan(_clock);
        plan.TryBegin(_printer);
        plan.Forget(_printer);
        Assert.True(plan.TryBegin(_printer));
    }

    private sealed class Clock : TimeProvider
    {
        public TimeSpan Now { get; set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Now.Ticks;
    }
}
