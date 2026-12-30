namespace PrinterApp.Bridge.Contract;

/// <summary>What is checked when nothing prints any more, in this order.</summary>
public enum TroubleStep { Network, Printer, Message, Queue, Windows }

/// <remarks>Skipped: could not be checked, or has no object; never to be shown as fine.</remarks>
public enum TroubleOutcome { Fine, Cause, Skipped }

/// <remarks>
/// PrinterMessage: the printer itself says what stops it, in its health. DocumentPaused: somebody paused it. DocumentHeld: the system does not send it, because it thinks that the printer is not ready.
/// DeletionStuck: a deleted document does not leave the queue. OldAddress: nobody answers where the system sends its documents; the printer was there before, perhaps.
/// </remarks>
public enum TroubleCause { NoNetwork, NoAnswer, PrinterMessage, ServiceStopped, QueuePaused, DocumentBlocked, DocumentPaused, DocumentHeld, DeletionStuck, MarkedOffline, OldAddress }

/// <remarks>AddressChanged: the printer had moved, and was found again. NotInSystem: no queue of the system is known to be its own. Unread: the system did not tell.
/// Untold: the printer answers, without saying how it is. StillWaiting: a document waits, nothing prints, and the system tells no reason.</remarks>
public enum TroubleNote { AddressChanged, NotInSystem, Unread, Untold, StillWaiting }

public sealed record TroubleCheck(string Id, TroubleStep Step);

/// <param name="Queue">The queue of the system that the cause is about.</param>
/// <param name="Document">The one that is blocked, which a repair would delete, or held.</param>
/// <param name="Others">The names of the other documents that will print from that queue. With a cause that is about a queue. When the queue is fine, those that wait.</param>
public sealed record TroubleFinding(TroubleOutcome Outcome, TroubleNote? Note = null, TroubleCause? Cause = null, string? Queue = null, BlockedDocument? Document = null, IReadOnlyList<string>? Others = null)
{
    /// <summary>Without the names, which may be private.</summary>
    public override string ToString() => $"{Outcome} {Cause}{Note}";
}

public sealed record BlockedDocument(int Number, string Name, long Sent)
{
    /// <summary>Without the name, which may be private.</summary>
    public override string ToString() => $"{nameof(BlockedDocument)} {Number}";
}

/// <summary>What the user agreed to: exactly what the finding said.</summary>
public sealed record TroubleRepair(string Id, TroubleCause Cause, string Queue, BlockedDocument? Document = null);

/// <remarks>Changed: the situation is no longer the one the user agreed to, and nothing was done. Refused: the system does not let this user do it. Late: asked, and not known to be done yet.</remarks>
public enum TroubleRepairOutcome { Done, Changed, Refused, Failed, Late }

public sealed record TroubleRepairResult(TroubleRepairOutcome Outcome);

/// <param name="Summary">What the user sees on the screen, and nothing else.</param>
public sealed record TroubleReport(string Summary);
