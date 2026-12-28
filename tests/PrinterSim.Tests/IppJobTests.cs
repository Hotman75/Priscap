using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Jobs;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>What happens to a job after it was accepted.</summary>
public sealed class IppJobTests : SimulatorTest
{
    private static readonly IppAttributes ManyCopies = new IppAttributes().Add("copies", IppValue.Integer(99));

    private static IppAttributes User(string name) => new IppAttributes().Add("requesting-user-name", IppValue.Text(IppTag.Name, name));

    [Fact]
    public async Task Jobs_can_be_found_by_number_by_address_and_in_the_lists()
    {
        var client = Client("printer");
        var first = await client.PrintAsync(TestPages.Small);
        var second = await client.PrintAsync(TestPages.Small);
        await client.WaitAsync(second, IppAnswers.Completed);

        var address = new IppAttributes().Add("job-uri", IppValue.Text(IppTag.Uri, $"ipp://127.0.0.1:{Simulator.Printer.Port}/ipp/print/{first}"));
        var byAddress = await client.SendAsync(IppOperation.GetJobAttributes, address, envelope: new() { HasTarget = false });
        Assert.Equal(["9"], byAddress.Group(IppTag.JobAttributes).Texts("job-state"));

        var completed = await client.SendAsync(IppOperation.GetJobs, IppTestClient.Keywords("which-jobs", "completed").With("limit", IppValue.Integer(1)));
        Assert.Equal(second, Assert.Single(completed.GroupsOf(IppTag.JobAttributes))["job-id"][0].AsInteger());
        Assert.Empty((await client.SendAsync(IppOperation.GetJobs)).GroupsOf(IppTag.JobAttributes));

        Assert.Equal(IppStatus.NotPossible, (await client.SendAsync(IppOperation.CancelJob, IppTestClient.JobId(first))).Status());
        Assert.Equal(IppStatus.NotFound, (await client.SendAsync(IppOperation.GetJobAttributes, IppTestClient.JobId(9999))).Status());
    }

    [Fact]
    public async Task A_job_being_printed_can_be_cancelled()
    {
        var client = Client("printer");
        var job = await client.PrintAsync(TestPages.Small, job: ManyCopies);
        await client.WaitAsync(job, IppAnswers.Processing);
        Assert.Equal(IppStatus.Ok, (await client.SendAsync(IppOperation.CancelJob, IppTestClient.JobId(job))).Status());
        var end = await client.WaitAsync(job, IppAnswers.Canceled);
        Assert.Equal(["job-canceled-by-user"], end.Texts("job-state-reasons"));
        Assert.InRange(end["job-impressions-completed"][0].AsInteger()!.Value, 0, 98);
    }

    [Fact]
    public async Task A_job_takes_only_one_document()
    {
        var client = Client("printer");
        var job = (await client.SendAsync(IppOperation.CreateJob)).JobId();
        Assert.Equal(IppStatus.Ok, (await Send()).Status());
        Assert.Equal(IppStatus.MultipleDocumentJobsNotSupported, (await Send()).Status());

        Task<IppMessage> Send() => client.SendAsync(IppOperation.SendDocument, Document(job, isLast: false), document: TestPages.Small);
    }

    [Fact]
    public async Task Close_job_prints_what_was_received()
    {
        var client = Client("printer");
        var job = (await client.SendAsync(IppOperation.CreateJob)).JobId();
        await client.SendAsync(IppOperation.SendDocument, Document(job, isLast: false), document: TestPages.Small);
        Assert.Equal(IppStatus.Ok, (await client.SendAsync(IppOperation.CloseJob, IppTestClient.JobId(job))).Status());
        await client.WaitAsync(job, IppAnswers.Completed);
        Assert.Equal(IppStatus.NotPossible, (await client.SendAsync(IppOperation.CloseJob, IppTestClient.JobId(job))).Status());

        var empty = (await client.SendAsync(IppOperation.CreateJob)).JobId();
        await client.SendAsync(IppOperation.CloseJob, IppTestClient.JobId(empty));
        await client.WaitAsync(empty, IppAnswers.Aborted);
    }

    [Fact]
    public async Task Cancel_my_jobs_leaves_those_of_the_others()
    {
        var client = Client("printer");
        var printing = await client.PrintAsync(TestPages.Small, User("other").With("document-format", IppValue.Text(IppTag.MimeMediaType, "image/pwg-raster")), ManyCopies);
        var mine = new List<int>();
        for (var i = 0; i < 2; i++) mine.Add((await client.SendAsync(IppOperation.CreateJob, User("me"))).JobId());

        var stranger = await client.SendAsync(IppOperation.CancelMyJobs, User("me").Add("job-ids", IppValue.Integer(printing), IppValue.Integer(mine[0])));
        Assert.Equal(IppStatus.NotAuthorized, stranger.Status());
        Assert.Equal([$"{printing}"], stranger.Unsupported().Texts("job-ids"));
        var unknown = await client.SendAsync(IppOperation.CancelMyJobs, User("me").With("job-ids", IppValue.Integer(999)));
        Assert.Equal(IppStatus.NotFound, unknown.Status());
        Assert.All(mine, id => Assert.Equal(JobState.Pending, Simulator.Printer.PrintQueue!.Find(id)!.State));

        Assert.Equal(IppStatus.Ok, (await client.SendAsync(IppOperation.CancelMyJobs, User("me"))).Status());
        Assert.All(mine, id => Assert.Equal(JobState.Canceled, Simulator.Printer.PrintQueue!.Find(id)!.State));
        Assert.False(Simulator.Printer.PrintQueue!.Find(printing)!.IsFinished);
    }

    [Fact]
    public async Task Identify_printer_is_recorded()
    {
        var client = Client("printer");
        var action = (await client.PrinterAsync()).Texts("identify-actions-supported")[0];
        var request = IppTestClient.Keywords("identify-actions", action, "invented").With("message", IppValue.Text(IppTag.Text, "Here"));
        var answer = await client.SendAsync(IppOperation.IdentifyPrinter, request);
        Assert.Equal(IppStatus.OkIgnoredOrSubstitutedAttributes, answer.Status());
        Assert.Equal(["invented"], answer.Unsupported().Texts("identify-actions"));
        var identification = Assert.Single(Simulator.Printer.Identifications);
        Assert.Equal([action], identification.Actions);
        Assert.Equal("Here", identification.Message);
    }

    [Fact]
    public async Task A_forgotten_job_is_closed_after_a_while()
    {
        using var queue = new PrintQueue(_ => 1, () => false, TimeSpan.FromMilliseconds(1), openJobLimit: TimeSpan.FromMilliseconds(300));
        var empty = queue.Create("empty", "me", new());
        var filled = queue.Create("filled", "me", new());
        queue.Receive(filled.Id, "image/jpeg", new byte[1]);
        Assert.Equal((JobState.Pending, JobState.Pending), (queue.Find(empty.Id)!.State, queue.Find(filled.Id)!.State));

        for (var i = 0; i < 1000 && queue.Jobs.Any(j => !j.IsFinished); i++) await Task.Delay(10, Cancel);
        Assert.Equal((JobState.Aborted, JobState.Completed), (queue.Find(empty.Id)!.State, queue.Find(filled.Id)!.State));
    }

    [Fact]
    public async Task A_page_interrupted_by_a_fault_is_printed_again()
    {
        var isStopped = false;
        var pageTime = TimeSpan.FromMilliseconds(200);
        using var queue = new PrintQueue(_ => 1, () => Volatile.Read(ref isStopped), pageTime, TimeSpan.FromMinutes(1));
        var job = queue.Create("one page", "me", new());
        queue.Receive(job.Id, "image/jpeg", new byte[1]);
        queue.Close(job.Id);
        await Until(JobState.Processing);
        Set(true);
        await Until(JobState.Stopped);
        Assert.Equal(0, queue.Find(job.Id)!.ImpressionsCompleted);

        var again = System.Diagnostics.Stopwatch.StartNew();
        Set(false);
        await Until(JobState.Completed);
        Assert.True(again.Elapsed > pageTime * 0.9, "The page was not started again.");
        Assert.Equal(1, queue.Find(job.Id)!.ImpressionsCompleted);

        void Set(bool value)
        {
            Volatile.Write(ref isStopped, value);
            queue.Wake();
        }

        async Task Until(JobState state)
        {
            for (var i = 0; i < 2000 && queue.Find(job.Id)!.State != state; i++) await Task.Delay(5, Cancel);
            Assert.Equal(state, queue.Find(job.Id)!.State);
        }
    }

    private static IppAttributes Document(int job, bool isLast) =>
        IppTestClient.JobId(job).With("document-format", IppTestClient.Pwg["document-format"][0]).With("last-document", IppValue.Boolean(isLast));
}
