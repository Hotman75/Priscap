using System.Net;
using System.Threading.Channels;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Discovery.Mdns;

/// <summary>
/// Puts the mDNS questions to one address, for a device on another network: what is sent to everyone
/// does not get there. Many devices do not answer, which is not an error.
/// </summary>
public sealed class MdnsAddressSource(DeviceAddress address, MdnsOptions? options = null) : IDiscoverySource
{
    /// <summary>A name may have several addresses.</summary>
    private const int MaximumAddresses = 4;

    private readonly MdnsOptions _options = options ?? new();

    public IAsyncEnumerable<Sighting> FindAsync(CancellationToken cancellationToken = default) => SightingStream.ReadAsync(AskAsync, cancellationToken);

    private async Task AskAsync(ChannelWriter<Sighting> found, CancellationToken cancellationToken)
    {
        var addresses = await HostAddresses.ResolveAsync(address.Host, cancellationToken);
        await Task.WhenAll(addresses.Take(MaximumAddresses).Select(a => MdnsConversation.HoldAsync(
            () => MdnsSocket.To(new(a, _options.DirectPort)), new ServiceResolver(announced => Locate(a, announced)), _options, found, cancellationToken)));
    }

    /// <summary>Only the address that was asked is known to lead to the device from here.</summary>
    private static IPAddress? Locate(IPAddress asked, IPAddress announced) =>
        announced.GetAddressBytes().AsSpan().SequenceEqual(asked.GetAddressBytes()) ? asked : null;
}
