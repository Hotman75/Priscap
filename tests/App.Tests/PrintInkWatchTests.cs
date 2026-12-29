using PrinterApp.App.Ink;

namespace PrinterApp.App.Tests;

public sealed class PrintInkWatchTests
{
    private static readonly TimeSpan[] NoWait = [TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero];

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 4)]
    public async Task Counters_that_still_move_are_read_once_more(bool isSettled, int readings)
    {
        var count = 0;
        var watch = new PrintInkWatch((_, _) => Task.FromResult(count++), _ => isSettled, NoWait);
        await watch.FollowAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);
        Assert.Equal(readings, count);
    }

    [Fact]
    public void The_last_reading_comes_soon_enough_to_be_of_the_print() =>
        Assert.True(PrintInkWatch.Waits.Aggregate((a, b) => a + b) < InkCauses.Aftermath);

    [Fact]
    public async Task Another_print_ends_the_watch()
    {
        var (count, printer) = (0, Guid.NewGuid());
        PrintInkWatch? watch = null;
        watch = new((id, _) =>
        {
            count++;
            watch!.Stop(id);
            return Task.CompletedTask;
        }, _ => false, NoWait);
        await watch.FollowAsync(printer, TestContext.Current.CancellationToken);
        Assert.Equal(1, count);
    }
}
