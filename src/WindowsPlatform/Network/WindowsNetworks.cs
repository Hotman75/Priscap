using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using PrinterApp.Phone;

namespace PrinterApp.WindowsPlatform.Network;

/// <summary>Finds the network of the home or of the office among those of this computer.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsNetworks : ILocalNetworks
{
    /// <summary>Never contacted: reserved for documentation.</summary>
    private static readonly IPEndPoint Elsewhere = new(IPAddress.Parse("192.0.2.1"), 9);

    public LocalNetwork? Find(string folder)
    {
        var cards = Cards();
        if (cards.Count == 0) return null;
        IReadOnlyList<JoinedNetwork> joined;
        try
        {
            joined = NetworkList.Read();
        }
        catch (COMException)
        {
            // The service of Windows that knows the networks is stopped.
            return null;
        }
        var usual = UsualAddress();
        var (card, network) = (from c in cards
                               join n in joined on c.Adapter equals n.Adapter
                               orderby n.Kind == NetworkKind.Public, !c.Address.Equals(usual)
                               select (c, n)).FirstOrDefault();
        return network is null ? null
            : new(network.Name, network.Kind == NetworkKind.Public, card.Address, card.PrefixLength, FirewallDoors.For(network.Kind, folder));
    }

    /// <summary>The Wi-Fi and the cables that lead somewhere. A tunnel or a virtual machine has no gateway, or no phone behind it.</summary>
    private static List<(Guid Adapter, IPAddress Address, int PrefixLength)> Cards()
    {
        var cards = new List<(Guid, IPAddress, int)>();
        foreach (var card in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (card.OperationalStatus != OperationalStatus.Up) continue;
            if (card.NetworkInterfaceType is not (NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.Wireless80211)) continue;
            if (!Guid.TryParse(card.Id, out var id)) continue;
            var addresses = card.GetIPProperties();
            if (!addresses.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))) continue;
            if (addresses.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork) is { } own)
                cards.Add((id, own.Address, own.PrefixLength));
        }
        return cards;
    }

    /// <summary>The address that Windows prefers to go out. Nothing is sent to learn it.</summary>
    private static IPAddress? UsualAddress()
    {
        try
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Connect(Elsewhere);
            return ((IPEndPoint)socket.LocalEndPoint!).Address;
        }
        catch (SocketException)
        {
            return null;
        }
    }
}
