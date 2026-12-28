using System.Collections.Concurrent;
using System.Net;
using System.Threading.Channels;

namespace PrinterApp.Discovery.Probing;

/// <summary>
/// Asks the printers this computer already knows, which also finds those that mDNS does not reach.
/// Only asks addresses of a private network. A printer that does not answer is left out.
/// </summary>
/// <param name="hosts">Anything <see cref="DeviceAddress"/> can read: names, IP addresses, full addresses. Read when the search starts.</param>
/// <param name="probe">Asks one address who is there.</param>
public sealed class KnownHostsSource(Func<IReadOnlyList<string>> hosts, Func<DeviceAddress, IDiscoverySource> probe) : IDiscoverySource
{
    private const int ParallelHosts = 8;

    public IAsyncEnumerable<Sighting> FindAsync(CancellationToken cancellationToken = default) => SightingStream.ReadAsync(AskAsync, cancellationToken);

    private async Task AskAsync(ChannelWriter<Sighting> found, CancellationToken cancellationToken)
    {
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = ParallelHosts, CancellationToken = cancellationToken };
        // A name and an IP address may lead to the same device, which is asked once.
        var asked = new ConcurrentDictionary<DeviceAddress, bool>();
        await Parallel.ForEachAsync(hosts().Select(DeviceAddress.TryParse).OfType<DeviceAddress>().Distinct(), parallel, async (host, token) =>
        {
            var addresses = await HostAddresses.ResolveAsync(host.Host, token);
            if (addresses.FirstOrDefault(PrivateNetworks.Contain) is not { } ip || DeviceAddress.TryParse(ip.ToString()) is not { } resolved) return;
            var address = host with { Host = resolved.Host };
            if (asked.TryAdd(address, true)) await AskAsync(address, found, token);
        });
    }

    private async Task AskAsync(DeviceAddress address, ChannelWriter<Sighting> found, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var sighting in probe(address).FindAsync(cancellationToken)) await found.WriteAsync(sighting, cancellationToken);
        }
        catch (DiscoveryException)
        {
            // Switched off, or replaced by something else since Windows learned about it.
        }
    }
}
