using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using PrinterApp.Devices.Identity;

namespace PrinterApp.WindowsPlatform.Network;

/// <summary>Asks Windows for the MAC address behind an IPv4 address of the same network.</summary>
[SupportedOSPlatform("windows")]
public sealed partial class ArpMacAddressReader : IMacAddressReader
{
    private const int MacLength = 6;

    public Task<PhysicalAddress?> ReadAsync(IPAddress address, CancellationToken cancellationToken)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address)) return Task.FromResult<PhysicalAddress?>(null);
        // Windows takes a few seconds to give up, and cannot be interrupted.
        return Task.Run(() => Read(address), CancellationToken.None).WaitAsync(cancellationToken);
    }

    private static PhysicalAddress? Read(IPAddress address)
    {
        var mac = new byte[MacLength];
        var length = (uint)mac.Length;
        var error = SendARP(BitConverter.ToUInt32(address.GetAddressBytes()), 0, mac, ref length);
        return error == 0 && length == MacLength && mac.Any(b => b != 0) ? new PhysicalAddress(mac) : null;
    }

    [LibraryImport("iphlpapi.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint SendARP(uint destination, uint source, [Out] byte[] mac, ref uint length);
}
