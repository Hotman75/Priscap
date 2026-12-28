using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Jobs;

namespace PrinterApp.PrinterSim.Printing;

/// <summary>The attributes of a job, as the printer gives them.</summary>
internal static class JobDescription
{
    private static readonly HashSet<string> GroupNames = ["all", "job-description", "job-template"];

    /// <summary>What every operation on a job answers.</summary>
    public static IppGroup Status(PrinterContext printer, PrintJob job) =>
        Group(printer, job, ["job-id", "job-uri", "job-state", "job-state-reasons"]);

    public static IppGroup Group(PrinterContext printer, PrintJob job, IReadOnlyCollection<string> requested)
    {
        var everything = requested.Any(GroupNames.Contains);
        var chosen = new IppAttributes();
        foreach (var (name, values) in All(printer, job).Where(a => everything || requested.Contains(a.Name))) chosen.Add(name, values);
        return new(IppTag.JobAttributes, chosen);
    }

    private static IppAttributes All(PrinterContext printer, PrintJob job)
    {
        var isDuplex = job.Attributes.Text("sides") is { } sides && sides != "one-sided";
        var sheets = isDuplex ? (job.ImpressionsCompleted + 1) / 2 : job.ImpressionsCompleted;
        var attributes = new IppAttributes()
            .Add("job-id", IppValue.Integer(job.Id))
            .Add("job-uri", IppValue.Text(IppTag.Uri, $"{printer.Uri}/{job.Id}"))
            .Add("job-printer-uri", IppValue.Text(IppTag.Uri, printer.Uri))
            .Add("job-name", IppValue.Text(IppTag.Name, job.Name))
            .Add("job-originating-user-name", IppValue.Text(IppTag.Name, job.UserName))
            .Add("job-state", IppValue.Enum((int)job.State))
            .Add("job-state-reasons", [.. job.Reasons.Select(IppValue.Keyword)])
            .Add("document-format", IppValue.Text(IppTag.MimeMediaType, job.Format))
            .Add("job-k-octets", IppValue.Integer((job.DocumentLength + 1023) / 1024))
            .Add("job-impressions", job.Impressions > 0 ? IppValue.Integer(job.Impressions) : IppValue.OutOfBand(IppTag.Unknown))
            .Add("job-impressions-completed", IppValue.Integer(job.ImpressionsCompleted))
            .Add("job-media-sheets-completed", IppValue.Integer(sheets))
            .Add("time-at-creation", IppValue.Integer(job.CreatedAt))
            .Add("time-at-processing", Time(job.StartedAt))
            .Add("time-at-completed", Time(job.FinishedAt))
            .Add("job-printer-up-time", IppValue.Integer(printer.Queue.UpTime));
        foreach (var (name, values) in job.Attributes) attributes.Add(name, values);
        return attributes;
    }

    private static IppValue Time(int? seconds) => seconds is { } value ? IppValue.Integer(value) : IppValue.OutOfBand(IppTag.NoValue);
}
