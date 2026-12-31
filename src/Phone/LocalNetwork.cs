using System.Net;

namespace PrinterApp.Phone;

/// <param name="Name">As Windows shows it, often the name of the Wi-Fi.</param>
/// <param name="IsPublic">Windows then keeps other devices from reaching this computer.</param>
/// <param name="Address">Of this computer on that network.</param>
/// <param name="Doors">Where Windows lets a phone of that network come in, the best first. None when it lets nothing in.</param>
public sealed record LocalNetwork(string Name, bool IsPublic, IPAddress Address, int PrefixLength, IReadOnlyList<PhoneDoor> Doors)
{
    /// <summary>Whether a request comes from this very network, and asks for the address given to the phone.</summary>
    public bool Holds(IPAddress phone, IPAddress asked)
    {
        ArgumentNullException.ThrowIfNull(phone);
        ArgumentNullException.ThrowIfNull(asked);
        return Plain(asked).Equals(Address) && new IPNetwork(Start(), PrefixLength).Contains(Plain(phone));
    }

    private static IPAddress Plain(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

    /// <summary>The first address of the network.</summary>
    private IPAddress Start()
    {
        var bytes = Address.GetAddressBytes();
        for (var i = 0; i < bytes.Length; i++)
        {
            var kept = Math.Clamp(PrefixLength - (8 * i), 0, 8);
            bytes[i] &= (byte)(0xFF << (8 - kept));
        }
        return new(bytes);
    }
}

/// <summary>What Windows says about the networks of this computer.</summary>
public interface ILocalNetworks
{
    /// <summary>The network where a phone would be: the Wi-Fi or the cable, never a private tunnel. Null without any.</summary>
    /// <param name="folder">Of the addresses to answer, without slashes.</param>
    LocalNetwork? Find(string folder);
}
