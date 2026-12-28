using System.Net;
using System.Net.NetworkInformation;
using PrinterApp.Devices.Identity;
using PrinterApp.Discovery;

namespace PrinterApp.Devices.Tests.Tools;

internal static class Sample
{
    public static readonly Guid Uuid = new("11111111-2222-3333-4444-555555555555");
    public static readonly Guid OtherUuid = new("99999999-2222-3333-4444-555555555555");
    public static readonly PhysicalAddress Mac = PhysicalAddress.Parse("02-00-00-00-00-01");

    public static DiscoveredDevice Device(string address, Guid? uuid = null, string? serial = null, string? model = "Test 100", int port = 631) =>
        new("Office", model, uuid, null, [IPAddress.Parse(address)], [new(ServiceType.Ipp, port, "ipp/print", DiscoveredService.NoText)]) { SerialNumber = serial };

    public static DeviceIdentity Who(Guid? uuid = null, string? serial = null, PhysicalAddress? mac = null, string? model = "Test 100") => new(model, uuid, serial, mac);
}
