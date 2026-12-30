namespace PrinterApp.Bridge.Contract;

public sealed record DocumentReference(string Id);

/// <param name="Ids">In the order of printing.</param>
public sealed record DocumentGroup(IReadOnlyList<string> Ids);

/// <param name="IsIncomplete">The end of the picture is missing from the file: that part is white.</param>
/// <param name="IsSigned">It carries a digital signature, which is not on a corrected copy.</param>
public sealed record OpenedDocument(string Id, string Name, int PageCount, bool IsIncomplete, bool IsSigned);

public enum DocumentChoiceStatus { Opened, Canceled, Locked }

/// <param name="LockedId">To give back with the password.</param>
/// <param name="Name">Of the file, without its folder. Empty when nothing was chosen.</param>
public sealed record DocumentChoice(DocumentChoiceStatus Status, OpenedDocument? Document, string? LockedId, string Name);

/// <summary>Files dropped on the window. The page never learns where they are.</summary>
public sealed record DroppedFiles(string Token);

public sealed record DocumentPassword(string LockedId, string Password);
