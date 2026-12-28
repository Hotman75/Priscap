using System.Net.Sockets;
using System.Threading.Channels;

namespace PrinterApp.Discovery.Mdns;

/// <summary>Asks the neighbours which printers and scanners they are.</summary>
public sealed class MdnsSource(MdnsOptions? options = null) : IDiscoverySource
{
    /// <summary>IPv6 starts a little later: what IPv4 finds comes first.</summary>
    private static readonly TimeSpan IPv6Delay = TimeSpan.FromMilliseconds(100);

    private readonly MdnsOptions _options = options ?? new();

    public IAsyncEnumerable<Sighting> FindAsync(CancellationToken cancellationToken = default) => SightingStream.ReadAsync(AskAllAsync, cancellationToken);

    private Task AskAllAsync(ChannelWriter<Sighting> found, CancellationToken cancellationToken) =>
        Task.WhenAll((_options.Links ?? MdnsLink.Active()).Select(l => AskAsync(l, found, cancellationToken)));

    private async Task AskAsync(MdnsLink link, ChannelWriter<Sighting> found, CancellationToken cancellationToken)
    {
        if (link.Address.AddressFamily == AddressFamily.InterNetworkV6) await Task.Delay(IPv6Delay, cancellationToken);
        await MdnsConversation.HoldAsync(() => MdnsSocket.OnLink(link), new ServiceResolver(link.Locate), _options, found, cancellationToken);
    }
}
