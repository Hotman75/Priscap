namespace PrinterApp.Bridge.Contract;

/// <summary>What was sent to a printer to change something in it, over the last seven days.</summary>
/// <param name="Actions">The latest first.</param>
public sealed record SentActions(IReadOnlyList<SentAction> Actions);

/// <param name="At">In milliseconds since 1970 (UTC).</param>
/// <param name="Colors">Of the cartridge it is about, as #RRGGBB; empty for anything else.</param>
/// <param name="Minutes">The delay that was asked for; null for anything else.</param>
/// <param name="Sound">The level that was asked for; null for anything else.</param>
/// <param name="Language">The code of the language that was asked for; null for anything else.</param>
public sealed record SentAction(long At, SentActionKind Kind, IReadOnlyList<string> Colors, int? Minutes, KeySoundLevel? Sound, string? Language, SentResult Result);

public enum SentActionKind
{
    /// <summary>To go on with a cartridge that is almost empty.</summary>
    ContinueWithCartridge,

    /// <summary>To go to sleep after another delay.</summary>
    Sleep,

    /// <summary>To make the sound of the keys louder or quieter.</summary>
    KeySound,

    /// <summary>To put its screen in another language.</summary>
    ScreenLanguage,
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

    /// <summary>It was sent, and the printer is still at the value it had.</summary>
    NotTaken,
}
