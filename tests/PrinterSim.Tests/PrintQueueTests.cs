using PrinterApp.PrinterSim.Jobs;

namespace PrinterApp.PrinterSim.Tests;

public sealed class PrintQueueTests
{
    private static int Add(PrintQueue queue)
    {
        var id = queue.Create("job", "me", new()).Id;
        queue.Receive(id, "image/jpeg", new byte[1]);
        return queue.Close(id).Id;
    }

    private static async Task UntilAsync(PrintQueue queue, int job, Func<PrintJob, bool> condition)
    {
        for (var i = 0; i < 2000 && !condition(queue.Find(job)!); i++) await Task.Delay(5, TestContext.Current.CancellationToken);
        Assert.True(condition(queue.Find(job)!), $"The job is {queue.Find(job)!.State}.");
    }

    [Fact]
    public async Task The_end_of_a_fault_is_seen_even_if_nobody_tells_it()
    {
        var isStopped = true;
        using var queue = new PrintQueue(_ => 1, () => Volatile.Read(ref isStopped), TimeSpan.Zero, TimeSpan.FromMinutes(1));
        var job = Add(queue);
        await UntilAsync(queue, job, j => j.Reasons is ["printer-stopped"]);
        Volatile.Write(ref isStopped, false); // no call to Wake
        await UntilAsync(queue, job, j => j.State == JobState.Completed);
    }

    [Fact]
    public async Task An_unexpected_error_aborts_the_job_and_not_the_queue()
    {
        var calls = 0;
        using var queue = new PrintQueue(
            _ => ++calls == 1 ? throw new InvalidOperationException("Unexpected.") : 1, () => false, TimeSpan.Zero, TimeSpan.FromMinutes(1));
        var (first, second) = (Add(queue), Add(queue));
        await UntilAsync(queue, second, j => j.State == JobState.Completed);
        Assert.Equal(JobState.Aborted, queue.Find(first)!.State);
        Assert.Equal(["aborted-by-system"], queue.Find(first)!.Reasons);
    }
}
