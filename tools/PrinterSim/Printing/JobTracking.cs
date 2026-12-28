using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Jobs;

namespace PrinterApp.PrinterSim.Printing;

/// <summary>The operations on jobs that already exist.</summary>
internal sealed class JobTracking(PrinterContext printer)
{
    public IppAnswer CancelJob(IppMessage request)
    {
        if (!printer.Queue.Cancel(JobTarget.Find(printer.Queue, request).Id)) throw AlreadyFinished();
        return new();
    }

    /// <summary>
    /// PWG 5100.11. With "job-ids", each one is checked first and nothing is cancelled if one is at fault;
    /// without, all the active jobs of the user are cancelled, even if there are none.
    /// </summary>
    public IppAnswer CancelMyJobs(IppMessage request)
    {
        var operation = request.Operation();
        var user = JobTarget.UserName(operation);
        var ids = operation["job-ids"].Select(v => v.AsInteger() ?? 0).ToList();
        var jobs = printer.Queue.Jobs;
        if (ids.Count == 0) ids = [.. jobs.Where(j => j.UserName == user && !j.IsFinished).Select(j => j.Id)];

        var known = jobs.ToDictionary(j => j.Id);
        RefuseIf(id => !known.ContainsKey(id), IppStatus.NotFound, "There is no such job.");
        RefuseIf(id => known[id].UserName != user, IppStatus.NotAuthorized, "This job belongs to someone else.");
        RefuseIf(id => known[id].IsFinished, IppStatus.NotPossible, "This job is already finished.");
        foreach (var id in ids) printer.Queue.Cancel(id);
        return new();

        void RefuseIf(Func<int, bool> isAtFault, IppStatus status, string message)
        {
            var atFault = ids.Where(isAtFault).Select(IppValue.Integer).ToList();
            if (atFault.Count > 0) throw new IppRefusal(status, message, new IppAttributes().Add("job-ids", atFault));
        }
    }

    public IppAnswer GetJobAttributes(IppMessage request)
    {
        var job = JobTarget.Find(printer.Queue, request);
        return new() { Groups = [JobDescription.Group(printer, job, Requested(request, "all"))] };
    }

    public IppAnswer GetJobs(IppMessage request)
    {
        var operation = request.Operation();
        var which = operation.Text("which-jobs") ?? "not-completed";
        if (!printer.Attributes().Lists("which-jobs-supported", which))
            throw new IppRefusal(IppStatus.AttributesOrValuesNotSupported, "This value of which-jobs is not supported.", operation.Only("which-jobs"));

        var jobs = printer.Queue.Jobs.Where(j => which == "all" || j.IsFinished == (which == "completed"));
        if (which == "completed") jobs = jobs.Reverse(); // the newest first
        if (operation.Flag("my-jobs") == true) jobs = jobs.Where(j => j.UserName == JobTarget.UserName(operation));
        if (operation.Number("limit") is { } limit) jobs = jobs.Take(limit);
        var requested = Requested(request, "job-id", "job-uri");
        return new() { Groups = [.. jobs.Select(j => JobDescription.Group(printer, j, requested))] };
    }

    private static string[] Requested(IppMessage request, params string[] usual)
    {
        var requested = request.Operation()["requested-attributes"];
        return requested.Count == 0 ? usual : [.. requested.Select(v => v.ToString())];
    }

    private static IppRefusal AlreadyFinished() => new(IppStatus.NotPossible, "The job is already finished.");
}
