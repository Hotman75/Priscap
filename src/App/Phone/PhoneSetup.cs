using PrinterApp.Phone;

namespace PrinterApp.App.Phone;

/// <summary>Reads the photos that phones take and that few programs can open.</summary>
public interface IPhotoConverter
{
    /// <summary>Writes the photo again as a JPEG, upright.</summary>
    /// <returns>False when this computer cannot read it.</returns>
    bool TryConvert(string photo, string jpeg);
}

/// <summary>What the system brings to the exchange with a phone.</summary>
/// <param name="Folder">The first part of the addresses, without slashes.</param>
/// <param name="FindPart">A file of the page that the phone shows, "index.html" for the page itself.</param>
/// <param name="OpenNetworkSettings">Where the user can call the network private. Any failure is thrown as it comes.</param>
public sealed record PhoneSetup(string Folder, ILocalNetworks Networks, IPhotoConverter Photos, Func<string, PhoneFile?> FindPart, Action OpenNetworkSettings)
{
    /// <summary>How often the network is looked at, while the code shows.</summary>
    public TimeSpan Pace { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>After this long without any phone, the code goes out.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromMinutes(15);

    public PhoneLimits Limits { get; init; } = new();
}
