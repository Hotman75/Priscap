using PrinterApp.Devices.Identity;
using PrinterApp.Discovery;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Devices.Finding;

/// <param name="Device">What answered; null when nothing did, or when its certificate was refused.</param>
public sealed record FindResult(FindStatus Status, DiscoveredDevice? Device = null, DeviceIdentity? Identity = null)
{
    public DeviceCertificate? Certificate { get; init; }
}
