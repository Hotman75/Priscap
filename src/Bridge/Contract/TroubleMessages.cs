namespace PrinterApp.Bridge.Contract;

/// <summary>What is checked when nothing prints any more, in this order.</summary>
public enum TroubleStep { Network, Printer, Message, Queue, Windows }

/// <remarks>Skipped: could not be checked, or has no object; never to be shown as fine.</remarks>
public enum TroubleOutcome { Fine, Cause, Skipped }

/// <remarks>
/// PrinterMessage: the printer itself says what stops it, in its health. DeletionStuck: a deleted document does not leave the queue.
/// OldAddress: the system sends its documents where the printer was before.
/// </remarks>
public enum TroubleCause { NoNetwork, NoAnswer, PrinterMessage, ServiceStopped, QueuePaused, DocumentBlocked, DeletionStuck, MarkedOffline, OldAddress }

/// <remarks>AddressChanged: the printer had moved, and was found again. NotInSystem: other programs do not know this printer. Unread: the system did not tell.</remarks>
public enum TroubleNote { AddressChanged, NotInSystem, Unread }

public sealed record TroubleCheck(string Id, TroubleStep Step);

/// <param name="Queue">The queue of the system that the cause is about.</param>
/// <param name="Document">The one that a repair would delete.</param>
/// <param name="Others">The names of the other documents that wait in that queue. Only with a cause that is about a queue.</param>
public sealed record TroubleFinding(TroubleOutcome Outcome, TroubleNote? Note = null, TroubleCause? Cause = null, string? Queue = null, BlockedDocument? Document = null, IReadOnlyList<string>? Others = null)
{
    /// <summary>Without the names, which may be private.</summary>
    public override string ToString() => $"{Outcome} {Cause}{Note}";
}

public sealed record BlockedDocument(int Number, string Name)
{
    /// <summary>Without the name, which may be private.</summary>
    public override string ToString() => $"{nameof(BlockedDocument)} {Number}";
}

/// <summary>What the user agreed to: exactly what the finding said.</summary>
public sealed record TroubleRepair(string Id, TroubleCause Cause, string Queue, BlockedDocument? Document = null);

/// <remarks>Changed: the situation is no longer the one the user agreed to, and nothing was done. Refused: the system does not let this user do it.</remarks>
public enum TroubleRepairOutcome { Done, Changed, Refused, Failed }

public sealed record TroubleRepairResult(TroubleRepairOutcome Outcome);
