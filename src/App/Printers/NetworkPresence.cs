using System.Net;
using System.Net.NetworkInformation;

namespace PrinterApp.App.Printers;

/// <summary>Whether this computer is on a network at all.</summary>
internal static class NetworkPresence
{
    /// <summary>When in doubt, yes: what comes next will tell more.</summary>
    public static bool IsConnected()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces().Any(card => card.OperationalStatus == OperationalStatus.Up
                && card.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                && LeadsSomewhere(card));
        }
        catch (NetworkInformationException)
        {
            return true;
        }
    }

    /// <summary>A virtual card for the virtual machines of this computer is always up, even without a network.</summary>
    private static bool LeadsSomewhere(NetworkInterface card)
    {
        var network = card.GetIPProperties();
        if (network.GatewayAddresses.Any(gateway => !gateway.Address.Equals(IPAddress.Any) && !gateway.Address.Equals(IPAddress.IPv6Any))) return true;
        return !card.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase) && network.UnicastAddresses.Any(own => !IsMadeUp(own.Address));
    }

    /// <summary>What a computer gives itself when nobody gave it an address.</summary>
    private static bool IsMadeUp(IPAddress address) => address.IsIPv6LinkLocal || address.GetAddressBytes() is [169, 254, _, _];
}
