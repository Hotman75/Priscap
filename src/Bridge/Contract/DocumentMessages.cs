namespace PrinterApp.Bridge.Contract;

public sealed record DocumentReference(string Id);

public sealed record OpenedDocument(string Id, string Name, int PageCount);

public enum DocumentChoiceStatus { Opened, Canceled, Locked }

/// <param name="LockedId">To give back with the password.</param>
/// <param name="Name">Of the file, without its folder. Empty when nothing was chosen.</param>
public sealed record DocumentChoice(DocumentChoiceStatus Status, OpenedDocument? Document, string? LockedId, string Name);

/// <summary>Files dropped on the window. The page never learns where they are.</summary>
public sealed record DroppedFiles(string Token);

public sealed record DocumentPassword(string LockedId, string Password);
