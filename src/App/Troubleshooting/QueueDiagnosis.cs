using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Queues;

namespace PrinterApp.App.Troubleshooting;

/// <summary>Finds what holds up the documents that other programs print.</summary>
internal static class QueueDiagnosis
{
    /// <summary>Whether something is worth a second look: a document may fail or leave in the seconds that follow.</summary>
    public static bool MayBePassing(IEnumerable<PrinterQueue> queues) =>
        queues.Any(q => q.Queue.Documents.Any(d => d.HasFailed || d.State is QueuedDocumentState.Deleting or QueuedDocumentState.Held));

    /// <summary>Whether documents should be on their way, and none is seen printing: one may be about to fail.</summary>
    public static bool IsAboutToPrint(IEnumerable<PrinterQueue> queues) =>
        queues.Any(q => q is { IsAstray: false, Queue: { IsPaused: false, IsMarkedOffline: false } }
            && q.Queue.Documents.Any(d => d.State == QueuedDocumentState.Waiting) && !q.Queue.Documents.Any(d => d.State == QueuedDocumentState.Printing));

    public static bool IsTryingAgain(IEnumerable<PrinterQueue> queues) => queues.Any(q => q.Queue.Documents.Any(d => d.State == QueuedDocumentState.Retrying));

    /// <param name="earlier">The same queues a moment before: a document counts as stuck only if it was already.</param>
    public static TroubleFinding OfQueue(IReadOnlyList<PrinterQueue> earlier, IReadOnlyList<PrinterQueue> now) =>
        First(earlier, now, BlockOf)
        // One document that is held stops no other: whatever stops them all is told first.
        ?? (First(earlier, now, HoldOf) is { } held ? now.Select(SetupOf).FirstOrDefault(f => f is not null) ?? held : null)
        ?? OfWaiting(earlier, now);

    private static TroubleFinding? First(IReadOnlyList<PrinterQueue> earlier, IReadOnlyList<PrinterQueue> now, Func<SystemPrinter?, PrinterQueue, TroubleFinding?> find) =>
        now.Select(q => find(EarlierOf(earlier, q), q)).FirstOrDefault(f => f is not null);

    private static SystemPrinter? EarlierOf(IEnumerable<PrinterQueue> earlier, PrinterQueue queue) => earlier.FirstOrDefault(e => e.Queue.Name == queue.Queue.Name)?.Queue;

    /// <summary>Nothing is known to be wrong. A document that waits while nothing prints is no good news either.</summary>
    private static TroubleFinding OfWaiting(IReadOnlyList<PrinterQueue> earlier, IReadOnlyList<PrinterQueue> now)
    {
        var used = now.Where(q => !q.IsAstray).ToList();
        if (used.Any(q => IsAboutToPrint([q]) && IsAboutToPrint(earlier.Where(e => e.Queue.Name == q.Queue.Name)) && Lasting(EarlierOf(earlier, q), q.Queue, d => d.State == QueuedDocumentState.Waiting) is not null))
            return new(TroubleOutcome.Skipped, TroubleNote.StillWaiting);
        string[] waiting = [.. used.SelectMany(q => q.Queue.Documents).Where(d => d.State == QueuedDocumentState.Waiting).Select(d => d.Name)];
        return new(TroubleOutcome.Fine, Others: waiting.Length > 0 ? waiting : null);
    }

    /// <summary>What does not prevent anything yet, but will at the next document.</summary>
    public static TroubleFinding OfSetup(IReadOnlyList<PrinterQueue> queues) =>
        queues.Select(SetupOf).FirstOrDefault(f => f is not null) ?? new(TroubleOutcome.Fine);

    private static TroubleFinding? BlockOf(SystemPrinter? earlier, PrinterQueue now)
    {
        var queue = now.Queue;
        // Its documents failed because of the address: deleting them would repair nothing.
        if (queue.Documents.Count > 0 && SetupOf(now) is { } setup) return setup;
        if (now.IsAstray) return null;
        if (queue.IsPaused) return Cause(TroubleCause.QueuePaused, queue);
        if (Lasting(earlier, queue, d => d.State == QueuedDocumentState.Deleting) is not null) return Cause(TroubleCause.DeletionStuck, queue);
        return Lasting(earlier, queue, d => d.HasFailed) is { } failed ? Cause(TroubleCause.DocumentBlocked, queue, failed) : null;
    }

    private static TroubleFinding? HoldOf(SystemPrinter? earlier, PrinterQueue now)
    {
        if (now.IsAstray) return null;
        if (Lasting(earlier, now.Queue, d => d.State == QueuedDocumentState.Held) is { } held) return Cause(TroubleCause.DocumentHeld, now.Queue, held);
        return Lasting(earlier, now.Queue, d => d.State == QueuedDocumentState.Paused) is { } paused ? Cause(TroubleCause.DocumentPaused, now.Queue, paused) : null;
    }

    private static QueuedDocument? Lasting(SystemPrinter? earlier, SystemPrinter now, Func<QueuedDocument, bool> isSo) =>
        now.Documents.FirstOrDefault(d => isSo(d) && earlier?.Documents.Any(e => isSo(e) && e.IsSameAs(d)) == true);

    private static TroubleFinding? SetupOf(PrinterQueue queue) =>
        queue.IsAstray ? Cause(TroubleCause.OldAddress, queue.Queue)
        : queue.Queue.IsMarkedOffline ? Cause(TroubleCause.MarkedOffline, queue.Queue)
        : null;

    private static TroubleFinding Cause(TroubleCause cause, SystemPrinter queue, QueuedDocument? held = null) =>
        new(TroubleOutcome.Cause, Cause: cause, Queue: queue.Name, Document: held is null ? null : new(held.Number, held.Name, held.Sent),
            Others: [.. queue.Documents.Where(d => d != held && d.WillPrint).Select(d => d.Name)]);
}
