namespace PrinterApp.Bridge.Contract;

/// <remarks>
/// PublicNetwork: Windows lets no device of this network in, until the user calls it private.
/// Blocked: the network is private, and Windows lets nothing in all the same.
/// Expired: nobody used the code for a while.
/// </remarks>
public enum PhoneStage { Off, Starting, Ready, PublicNetwork, NoNetwork, Blocked, Expired }

/// <param name="Size">How many squares on each side, without a margin.</param>
/// <param name="Outline">The dark squares, as the path of an SVG where each square is one unit wide.</param>
public sealed record PhoneCodeDrawing(int Size, string Outline);

/// <param name="Pages">Zero when a password is needed to know.</param>
/// <param name="Size">In bytes.</param>
/// <param name="Picture">The address of a small picture of a photo. Null for a PDF.</param>
public sealed record ReceivedFile(string Id, string Name, int Pages, long Size, string? Picture);

/// <param name="Id">Drawn by the screen that shows the code, for as long as it is shown.</param>
public sealed record PhoneVisit(string Id);

/// <param name="Most">How many files there is room for.</param>
public sealed record TakeReceivedRequest(int Most);

public sealed record ReceivedFileReference(string Id);

/// <param name="Network">Its name, as Windows shows it. Empty without a network.</param>
/// <param name="Code">Only when a phone can come in.</param>
/// <param name="Files">What the phone sent and that was neither printed nor deleted. They stay when the code goes out.</param>
/// <param name="Arriving">How many files are on their way.</param>
public sealed record PhoneState(PhoneStage Stage, string Network, PhoneCodeDrawing? Code, IReadOnlyList<ReceivedFile> Files, int Arriving);

/// <param name="Token">Opens the file once, like one that was dropped on the window.</param>
public sealed record TakenFile(string Name, string Token);

/// <param name="Left">How many still wait, for want of room.</param>
public sealed record TakenFiles(IReadOnlyList<TakenFile> Files, int Left);
