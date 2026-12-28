using System.Net.NetworkInformation;
using PrinterApp.Discovery;

namespace PrinterApp.Devices.Identity;

/// <summary>What stays the same when a device changes address. All of it is private data.</summary>
public sealed record DeviceIdentity(string? Model, Guid? Uuid, string? SerialNumber, PhysicalAddress? MacAddress)
{
    public static DeviceIdentity Of(DiscoveredDevice device, PhysicalAddress? macAddress = null) =>
        new(device.Model, device.Uuid, device.SerialNumber, macAddress);

    /// <summary>False when nothing in it can tell two devices of the same model apart.</summary>
    public bool IsUnique => HasStrongProof || MacAddress is not null;

    private bool HasStrongProof => Uuid is not null || SerialNumber is not null;

    /// <summary>
    /// One difference in the UUID or the serial number is enough to refuse. The MAC address only counts
    /// when neither side has any of them: a Wi-Fi repeater may show its own for several printers. A
    /// different one proves nothing, since it changes between Wi-Fi and cable.
    /// </summary>
    public IdentityMatch Compare(DeviceIdentity other)
    {
        IdentityMatch[] strong = [Compare(Uuid, other.Uuid), Compare(SerialNumber?.ToUpperInvariant(), other.SerialNumber?.ToUpperInvariant())];
        if (strong.Contains(IdentityMatch.Different)) return IdentityMatch.Different;
        if (strong[0] == IdentityMatch.Same) return IdentityMatch.Same;
        // Two makers may give the same serial number.
        if (!HasSameModel(other)) return IdentityMatch.Unknown;
        if (strong[1] == IdentityMatch.Same) return IdentityMatch.Same;
        return !HasStrongProof && !other.HasStrongProof && Compare(MacAddress, other.MacAddress) == IdentityMatch.Same ? IdentityMatch.Same : IdentityMatch.Unknown;
    }

    public bool HasSameModel(DeviceIdentity other) => Model is not null && string.Equals(Model, other.Model, StringComparison.OrdinalIgnoreCase);

    /// <summary>Adds what the same device tells now and did not before.</summary>
    public DeviceIdentity CompletedBy(DeviceIdentity seen) =>
        new(Model ?? seen.Model, Uuid ?? seen.Uuid, SerialNumber ?? seen.SerialNumber, seen.MacAddress ?? MacAddress);

    /// <summary>Leaves out the private data, so that it cannot end in a log by accident.</summary>
    public override string ToString() => $"{nameof(DeviceIdentity)} {Model}";

    private static IdentityMatch Compare<T>(T? mine, T? theirs) =>
        mine is null || theirs is null ? IdentityMatch.Unknown : mine.Equals(theirs) ? IdentityMatch.Same : IdentityMatch.Different;
}
