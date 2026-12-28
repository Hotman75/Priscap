using System.Globalization;
using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Jobs;

namespace PrinterApp.PrinterSim.Printing;

/// <summary>Which job a request is about, and who asks.</summary>
internal static class JobTarget
{
    public static string UserName(IppAttributes operation) => operation.Text("requesting-user-name") ?? "anonymous";

    public static PrintJob Find(PrintQueue queue, IppMessage request)
    {
        var operation = request.Operation();
        var id = operation.Number("job-id") ?? FromUri(operation.Text("job-uri"));
        return queue.Find(id) ?? throw new IppRefusal(IppStatus.NotFound, "There is no such job.");
    }

    private static int FromUri(string? uri) =>
        int.TryParse(uri?[(uri.LastIndexOf('/') + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? id : throw new IppRefusal(IppStatus.BadRequest, "job-id or job-uri expected.");
}
