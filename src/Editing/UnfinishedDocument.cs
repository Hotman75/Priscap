namespace PrinterApp.Editing;

/// <summary>A document that the app did not close: it was stopped before.</summary>
/// <param name="Id">For <see cref="WorkStore"/>.</param>
/// <param name="NeedsPassword">One of its files is protected, and its password was not kept.</param>
public sealed record UnfinishedDocument(string Id, string Name, int PageCount, DateTimeOffset Changed, bool NeedsPassword);
