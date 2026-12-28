using PrinterApp.PrinterSim.Jobs;

namespace PrinterApp.PrinterSim.Documents;

/// <summary>Where the printed documents land: in memory for the tests, and in a folder if one is given.</summary>
public sealed class DocumentTray(string? folder)
{
    private const int Kept = 20;

    private readonly Lock _gate = new();
    private readonly Queue<ReceivedDocument> _documents = [];

    /// <summary>The last ones, from the oldest to the newest.</summary>
    public IReadOnlyList<ReceivedDocument> Documents
    {
        get { lock (_gate) return [.. _documents]; }
    }

    /// <returns>The number of impressions.</returns>
    internal int Deliver(PrintJob job)
    {
        var document = ReceivedDocument.Open(job.Id, job.Format, job.Document, job.Attributes);
        if (folder is not null) DocumentFolder.Save(folder, document);
        lock (_gate)
        {
            _documents.Enqueue(document);
            if (_documents.Count > Kept) _documents.Dequeue();
        }
        return document.PageCount * (job.Attributes["copies"] is [var copies, ..] ? copies.AsInteger() ?? 1 : 1);
    }
}
