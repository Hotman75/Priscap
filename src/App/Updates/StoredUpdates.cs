using PrinterApp.Updates;

namespace PrinterApp.App.Updates;

/// <summary>What is remembered from one session to the next.</summary>
/// <param name="LastRequest">Answered or not: a server is not asked more than once a day.</param>
/// <param name="LastCheck">The last one that got an answer.</param>
/// <param name="Found">A version newer than this one.</param>
/// <param name="Installing">The version that the next start should be.</param>
internal sealed record StoredUpdates(DateTimeOffset? LastRequest, DateTimeOffset? LastCheck, Release? Found, DateTimeOffset? LastAnnounced, string? Installing)
{
    public static StoredUpdates None { get; } = new(null, null, null, null, null);
}
