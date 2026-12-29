namespace PrinterApp.Bridge.Contract;

/// <summary>What was sent to a printer to change something in it, over the last seven days.</summary>
/// <param name="Actions">The latest first.</param>
public sealed record SentActions(IReadOnlyList<SentAction> Actions);

/// <param name="At">In milliseconds since 1970 (UTC).</param>
/// <param name="Colors">Of the cartridge it is about, as #RRGGBB.</param>
public sealed record SentAction(long At, SentActionKind Kind, IReadOnlyList<string> Colors, SentResult Result);

public enum SentActionKind
{
    /// <summary>To go on with a cartridge that is almost empty.</summary>
    ContinueWithCartridge,
}

public enum SentResult
{
    /// <summary>The printer did not answer: it may not even have received it.</summary>
    Unknown,

    /// <summary>The printer was read again: it took it.</summary>
    Accepted,

    /// <summary>The printer took it, and another of its values changed at the same time.</summary>
    AcceptedWithOtherChanges,

    /// <summary>It was sent, and the printer still waits.</summary>
    NotResumed,
}
