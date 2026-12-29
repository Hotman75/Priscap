namespace PrinterApp.Devices.Writing;

internal enum WriteOutcome
{
    /// <summary>The printer took the change, and nothing else moved.</summary>
    Done,

    /// <summary>The printer took the change, but another value of the same page is no longer what it was.</summary>
    DoneWithOtherChanges,

    /// <summary>The printer does not offer this change now: nothing was sent.</summary>
    NotOffered,

    /// <summary>The printer could not be read: nothing was sent.</summary>
    NoAnswer,

    /// <summary>It was sent, and the printer still asks for it.</summary>
    NotTaken,

    /// <summary>It was sent, and the printer could not be read again.</summary>
    Unverified,
}
