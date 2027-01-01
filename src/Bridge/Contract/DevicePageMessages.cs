namespace PrinterApp.Bridge.Contract;

/// <remarks>
/// Unverified: the printer signs its page with a certificate nobody vouches for, and the user has not accepted it yet.
/// Stopped: the browser that showed the page broke down.
/// </remarks>
public enum DevicePagePhase { Opening, Shown, Unverified, NoAnswer, Stopped }

/// <summary>What the page asked for and did not get.</summary>
/// <remarks>Link: an address outside the printer. Download: a file.</remarks>
public enum DevicePageRefusal { Link, Download }

/// <param name="Visit">Drawn by the screen that shows the page, for as long as it is shown.</param>
public sealed record OpenDevicePageRequest(string Visit, string PrinterId);

/// <summary>Where the page goes in the window, in the units of the interface.</summary>
/// <param name="Scale">Pixels of the screen in one of these units, zoom included.</param>
/// <param name="IsCovered">Something of the interface lies over the place: the page would hide it.</param>
public sealed record DevicePagePlace(string Visit, double Left, double Top, double Width, double Height, double Scale, bool IsCovered);

/// <param name="Certificate">The one the user was asked about: another may have come since.</param>
public sealed record TrustDevicePageRequest(string Visit, string Certificate);

public sealed record DevicePageVisit(string Visit);

/// <param name="Address">What is shown, or was asked for. Null until the printer answered.</param>
/// <param name="Certificate">The fingerprint of the one that waits for the user, when unverified.</param>
/// <param name="HasNewCertificate">The user accepted another certificate for this printer before.</param>
/// <param name="Refused">Forgotten as soon as the page goes elsewhere.</param>
public sealed record DevicePageState(
    string Visit,
    DevicePagePhase Phase,
    string? Address = null,
    string? Certificate = null,
    bool HasNewCertificate = false,
    DevicePageRefusal? Refused = null);
