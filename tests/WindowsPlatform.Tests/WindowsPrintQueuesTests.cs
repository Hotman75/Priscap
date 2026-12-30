using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using PrinterApp.Devices.Queues;
using PrinterApp.WindowsPlatform.Printing;
using PrinterApp.WindowsPlatform.Printing.Spooler;

namespace PrinterApp.WindowsPlatform.Tests;

/// <summary>Only reads: the queues of this machine are those of somebody.</summary>
[SupportedOSPlatform("windows")]
public class WindowsPrintQueuesTests
{
    [Theory]
    [InlineData(0x0, QueuedDocumentState.Waiting)]
    [InlineData(0x8, QueuedDocumentState.Waiting)]
    [InlineData(0x10, QueuedDocumentState.Printing)]
    [InlineData(0x1, QueuedDocumentState.Paused)]
    [InlineData(0x2, QueuedDocumentState.Failed)]
    [InlineData(0x12, QueuedDocumentState.Retrying)]
    [InlineData(0x212, QueuedDocumentState.Failed)]
    [InlineData(0x200, QueuedDocumentState.Failed)]
    [InlineData(0x400, QueuedDocumentState.Failed)]
    [InlineData(0x6, QueuedDocumentState.Deleting)]
    [InlineData(0x100, QueuedDocumentState.Deleting)]
    [InlineData(0x20, QueuedDocumentState.Held)]
    [InlineData(0x50, QueuedDocumentState.Held)]
    [InlineData(0x80, QueuedDocumentState.Printed)]
    [InlineData(0x2001, QueuedDocumentState.Printed)]
    public void Reads_the_state_of_a_document(uint status, QueuedDocumentState expected) => Assert.Equal(expected, JobStatus.Of(status));

    [Fact]
    public void The_descriptions_have_the_size_that_Windows_gives_them()
    {
        Assert.SkipUnless(Environment.Is64BitProcess, "Sizes of a 64-bit system.");
        Assert.Equal((136, 96), (Unsafe.SizeOf<PrinterInfo>(), Unsafe.SizeOf<JobInfo>()));
    }

    [Fact]
    public void Reads_the_queues_of_this_machine()
    {
        try
        {
            var queues = new WindowsPrintQueues().Read();
            Assert.All(queues, queue => Assert.NotEmpty(queue.Name));
            Assert.Equal(queues.Count, queues.Select(q => q.Name).Distinct().Count());
        }
        catch (PrintQueueException ex) when (ex.Problem == PrintQueueProblem.ServiceStopped)
        {
            Assert.Skip("Nothing prints on this machine.");
        }
    }

    [Fact]
    public void A_queue_that_does_not_exist_is_an_error_that_is_told() =>
        Assert.Throws<PrintQueueException>(() => new WindowsPrintQueues().SetPaused("no such queue 7f3a", false));
}
