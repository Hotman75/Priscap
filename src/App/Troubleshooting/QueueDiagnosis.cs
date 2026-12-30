using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Queues;

namespace PrinterApp.App.Troubleshooting;

/// <summary>Finds what holds up the documents that other programs print.</summary>
internal static class QueueDiagnosis
{
    /// <summary>Whether something is worth a second look: a document may fail or leave in the seconds that follow.</summary>
    public static bool MayBePassing(IEnumerable<PrinterQueue> queues) =>
        queues.Any(q => q.Queue.Documents.Any(d => d.HasFailed || d.State == QueuedDocumentState.Deleting));

    public static bool IsTryingAgain(IEnumerable<PrinterQueue> queues) => queues.Any(q => q.Queue.Documents.Any(d => d.State == QueuedDocumentState.Retrying));

    /// <param name="earlier">The same queues a moment before: a document counts as stuck only if it was already.</param>
    public static TroubleFinding OfQueue(IReadOnlyList<PrinterQueue> earlier, IReadOnlyList<PrinterQueue> now) =>
        now.Select(q => OfQueue(earlier.FirstOrDefault(e => e.Queue.Name == q.Queue.Name), q)).FirstOrDefault(f => f is not null) ?? new(TroubleOutcome.Fine);

    /// <summary>What does not prevent anything yet, but will at the next document.</summary>
    public static TroubleFinding OfSetup(IReadOnlyList<PrinterQueue> queues) =>
        queues.Select(SetupOf).FirstOrDefault(f => f is not null) ?? new(TroubleOutcome.Fine);

    private static TroubleFinding? OfQueue(PrinterQueue? earlier, PrinterQueue now)
    {
        var queue = now.Queue;
        // Its documents failed because of the address: deleting them would repair nothing.
        if (queue.Documents.Count > 0 && SetupOf(now) is { } setup) return setup;
        if (now.IsAstray) return null;
        if (queue.IsPaused) return Cause(TroubleCause.QueuePaused, queue);
        if (Lasting(d => d.State == QueuedDocumentState.Deleting) is not null) return Cause(TroubleCause.DeletionStuck, queue);
        return Lasting(d => d.HasFailed) is { } failed
            ? Cause(TroubleCause.DocumentBlocked, queue, failed) with { Document = new(failed.Number, failed.Name) }
            : null;

        QueuedDocument? Lasting(Func<QueuedDocument, bool> isHeld) => queue.Documents.FirstOrDefault(d =>
            isHeld(d) && earlier?.Queue.Documents.Any(e => isHeld(e) && e.Number == d.Number && e.Name == d.Name) == true);
    }

    private static TroubleFinding? SetupOf(PrinterQueue queue) =>
        queue.IsAstray ? Cause(TroubleCause.OldAddress, queue.Queue)
        : queue.Queue.IsMarkedOffline ? Cause(TroubleCause.MarkedOffline, queue.Queue)
        : null;

    private static TroubleFinding Cause(TroubleCause cause, SystemPrinter queue, QueuedDocument? blocked = null) =>
        new(TroubleOutcome.Cause, Cause: cause, Queue: queue.Name, Others: [.. queue.Documents.Where(d => d != blocked && d.State != QueuedDocumentState.Deleting).Select(d => d.Name)]);
}
