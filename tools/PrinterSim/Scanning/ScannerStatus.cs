using System.Diagnostics;
using System.Text;

namespace PrinterApp.PrinterSim.Scanning;

/// <summary>Writes the status page of a scanner, with its recent scans.</summary>
internal static class ScannerStatus
{
    public static byte[] Write(string version, string state, string feeder, IReadOnlyList<ScanJob> jobs)
    {
        var text = new StringBuilder($"""
            <?xml version="1.0" encoding="UTF-8"?>
            <scan:ScannerStatus xmlns:scan="http://schemas.hp.com/imaging/escl/2011/05/03" xmlns:pwg="http://www.pwg.org/schemas/2010/12/sm">
              <pwg:Version>{version}</pwg:Version>
              <pwg:State>{state}</pwg:State>
              <scan:AdfState>{feeder}</scan:AdfState>

            """);
        if (jobs.Count > 0)
        {
            text.Append("  <scan:Jobs>\n");
            foreach (var job in jobs) text.Append(Describe(job));
            text.Append("  </scan:Jobs>\n");
        }
        return Encoding.UTF8.GetBytes(text.Append("</scan:ScannerStatus>\n").ToString());
    }

    private static string Describe(ScanJob job) => $"""
            <scan:JobInfo>
              <pwg:JobUri>{EsclEndpoint.Jobs}/{job.Id}</pwg:JobUri>
              <pwg:JobUuid>{job.Id}</pwg:JobUuid>
              <scan:Age>{(int)Stopwatch.GetElapsedTime(job.CreatedAt).TotalSeconds}</scan:Age>
              <pwg:ImagesCompleted>{job.PagesDelivered}</pwg:ImagesCompleted>
              <pwg:ImagesToTransfer>{job.PageCount - job.PagesDelivered}</pwg:ImagesToTransfer>
              <pwg:JobState>{job.State}</pwg:JobState>
              <pwg:JobStateReasons><pwg:JobStateReason>{Reason(job.State)}</pwg:JobStateReason></pwg:JobStateReasons>
            </scan:JobInfo>

        """;

    private static string Reason(ScanJobState state) => state switch
    {
        ScanJobState.Processing => "JobScanning",
        ScanJobState.Completed => "JobCompletedSuccessfully",
        ScanJobState.Canceled => "JobCanceledByUser",
        _ => "AbortedBySystem",
    };
}
