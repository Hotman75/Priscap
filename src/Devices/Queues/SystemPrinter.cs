namespace PrinterApp.Devices.Queues;

/// <summary>A printer as the system knows it, with the documents that other programs sent to it.</summary>
/// <param name="Driver">Often names the model, even when the user renamed the queue.</param>
/// <param name="Hosts">Where the queue sends its documents now, names or addresses. Empty when the system does not tell.</param>
/// <param name="IsMarkedOffline">The system keeps the documents, whatever the printer says.</param>
/// <param name="Documents">In the order of printing. Empty until they are read.</param>
public sealed record SystemPrinter(
    string Name, string Driver, IReadOnlyList<string> Hosts, bool IsPaused, bool IsMarkedOffline, IReadOnlyList<QueuedDocument> Documents)
{
    /// <summary>Without the names, which may be private.</summary>
    public override string ToString() => $"{nameof(SystemPrinter)} ({Documents.Count} documents)";
}

/// <param name="Number">What the system calls it, among the documents of its queue.</param>
public sealed record QueuedDocument(int Number, string Name, QueuedDocumentState State)
{
    public bool HasFailed => State is QueuedDocumentState.Failed or QueuedDocumentState.Retrying;

    /// <summary>Without the name, which may be private.</summary>
    public override string ToString() => $"{nameof(QueuedDocument)} {Number} ({State})";
}

/// <remarks>Failed: the system gave up on it, and it holds up the next ones. Retrying: it failed too, but is still being sent. Deleting: asked, not done yet.</remarks>
public enum QueuedDocumentState { Waiting, Printing, Paused, Failed, Retrying, Deleting }
