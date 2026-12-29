namespace PrinterApp.Bridge.Contract;

/// <summary>Who brings the new versions of this copy of the app.</summary>
public enum UpdateSource { None, Releases, Store }

/// <remarks>Waiting: received, it installs once nothing prints or scans.</remarks>
public enum UpdateStage { Idle, Checking, Available, Downloading, Waiting, Installing }

public enum UpdateProblem { CheckFailed, DownloadFailed, Untrusted, InstallFailed }

/// <param name="Size">To download, in bytes.</param>
/// <param name="English">What is new, one sentence each.</param>
public sealed record UpdateOffer(string Version, long Size, IReadOnlyList<string> English, IReadOnlyList<string> French);

/// <param name="LastCheck">The last one that got an answer, in milliseconds since 1970.</param>
/// <param name="Received">Bytes downloaded so far.</param>
/// <param name="IsAnnounced">The new version is worth a banner now, not only a line in the settings.</param>
/// <param name="IsJustInstalled">This is the first start of a new version.</param>
public sealed record UpdateState(
    UpdateSource Source, UpdateStage Stage, long? LastCheck, UpdateOffer? Offer, long Received, UpdateProblem? Problem, bool IsAnnounced, bool IsJustInstalled);
