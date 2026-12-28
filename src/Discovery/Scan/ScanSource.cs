using System.Net;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace PrinterApp.Discovery.Scan;

/// <summary>
/// Tries the printing ports of a range of addresses, for the networks mDNS does not reach.
/// To be created only when the user asks for it: some networks forbid scans.
/// </summary>
public sealed class ScanSource(
    IReadOnlyList<ScanRange> ranges,
    ScanOptions? options = null,
    IPortConnector? connector = null,
    IPortIdentifier? identifier = null,
    TimeProvider? clock = null) : IDiscoverySource
{
    private readonly ScanOptions _options = options ?? new();
    private readonly IPortConnector _connector = connector ?? new TcpPortConnector();
    private readonly IPortIdentifier _identifier = identifier ?? new ProtocolIdentifier();

    public async IAsyncEnumerable<Sighting> FindAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var pacer = new Pacer(clock ?? TimeProvider.System, _options.Rate);
        var channel = Channel.CreateUnbounded<Sighting>();
        var hosts = ranges.SelectMany(r => r.Addresses).Distinct();
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = _options.ParallelHosts, CancellationToken = stop.Token };
        var running = Parallel.ForEachAsync(hosts, parallel, async (host, token) => await ScanAsync(host, pacer, channel.Writer, token))
            .ContinueWith(t => channel.Writer.TryComplete(t.Exception?.InnerException), TaskScheduler.Default);
        try
        {
            await foreach (var sighting in channel.Reader.ReadAllAsync(cancellationToken)) yield return sighting;
        }
        finally
        {
            await stop.CancelAsync();
            await running;
        }
    }

    private async Task ScanAsync(IPAddress host, Pacer pacer, ChannelWriter<Sighting> found, CancellationToken cancellationToken)
    {
        if (await TryAsync(ScanPorts.Printing)) await TryAsync(ScanPorts.Confirming);

        async Task<bool> TryAsync(IReadOnlyList<int> ports)
        {
            var any = false;
            foreach (var endpoint in ports.Select(p => new IPEndPoint(host, p)))
            {
                await pacer.WaitAsync(cancellationToken);
                if (!await _connector.IsOpenAsync(endpoint, cancellationToken)) continue;
                any = true;
                if (await _identifier.IdentifyAsync(endpoint, () => pacer.WaitAsync(cancellationToken), cancellationToken) is { } sighting) found.TryWrite(sighting);
            }
            return any;
        }
    }
}
