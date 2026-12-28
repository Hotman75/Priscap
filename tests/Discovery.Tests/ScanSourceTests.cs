using System.Collections.Concurrent;
using System.Net;
using PrinterApp.Discovery.Scan;

namespace PrinterApp.Discovery.Tests;

public class ScanSourceTests
{
    private static readonly ScanRange Range = ScanRange.TryParse("192.168.1.0/24")!;

    [Fact]
    public async Task Rate_ports_and_range_are_bounded()
    {
        var network = new FakeNetwork(("192.168.1.20", 631), ("192.168.1.20", 80), ("192.168.1.30", 80), ("192.168.1.40", 9100));
        var found = await ScanAsync(network, new() { Rate = 1000, ParallelHosts = 1 });

        Assert.All(network.Contacts, c => Assert.Contains(c.Endpoint.Address, Range.Addresses));
        Assert.Equal(254 * 2, network.Contacts.Count(c => c.Endpoint.Port is 631 or 9100 && !c.IsReading));
        // The web ports are tried on the two hosts that print, and nowhere else.
        Assert.Equal(["192.168.1.20", "192.168.1.40"], network.Contacts.Where(c => c.Endpoint.Port is 80 or 443).Select(c => c.Endpoint.Address.ToString()).Distinct());
        Assert.All(network.Contacts, c => Assert.Contains(c.Endpoint.Port, (int[])[631, 9100, 80, 443]));
        Assert.Equal(["192.168.1.20:631", "192.168.1.20:80", "192.168.1.40:9100"], found.Select(s => $"{s.Addresses[0]}:{s.Service.Port}"));

        var times = network.Contacts.Select(c => c.At).ToList();
        for (var i = ScanOptions.MaximumRate; i < times.Count; i++)
            Assert.True(times[i] - times[i - ScanOptions.MaximumRate] >= TimeSpan.FromSeconds(1), $"Too many connections around {times[i]}.");
    }

    [Fact]
    public async Task Hosts_are_scanned_together_up_to_a_limit_and_at_the_same_rate()
    {
        var network = new FakeNetwork { HoldsUntil = 4 };
        await ScanAsync(network, new() { Rate = 50, ParallelHosts = 4 });
        Assert.Equal(4, network.MostAtOnce);
        Assert.True(network.Clock.Now >= TimeSpan.FromSeconds((254 * 2 - 1) / 50.0));
    }

    [Fact]
    public async Task Nothing_is_sent_before_the_enumeration_nor_after_it_stops()
    {
        var network = new FakeNetwork(("192.168.1.1", 631));
        var source = Source(network, new() { ParallelHosts = 1 });
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Empty(network.Contacts);
        await foreach (var _ in source.FindAsync(TestContext.Current.CancellationToken)) break;
        var count = network.Contacts.Count;
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal(count, network.Contacts.Count);
    }

    private static ScanSource Source(FakeNetwork network, ScanOptions options) => new([Range, Range], options, network, network, network.Clock);

    private static async Task<List<Sighting>> ScanAsync(FakeNetwork network, ScanOptions options)
    {
        var found = new List<Sighting>();
        await foreach (var sighting in Source(network, options).FindAsync(TestContext.Current.CancellationToken)) found.Add(sighting);
        return found;
    }

    private sealed record Contact(IPEndPoint Endpoint, bool IsReading, TimeSpan At);

    private sealed class FakeNetwork(params (string Address, int Port)[] open) : IPortConnector, IPortIdentifier
    {
        private readonly TaskCompletionSource _enough = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _now, _most;

        public LeapingClock Clock { get; } = new();

        public ConcurrentQueue<Contact> Contacts { get; } = new();

        /// <summary>Nobody gets an answer before this many hosts are being tried at once.</summary>
        public int HoldsUntil { get; init; } = 1;

        public int MostAtOnce => _most;

        public async Task<bool> IsOpenAsync(IPEndPoint endpoint, CancellationToken cancellationToken)
        {
            Contacts.Enqueue(new(endpoint, IsReading: false, Clock.Now));
            var now = Interlocked.Increment(ref _now);
            InterlockedMax(now);
            if (now >= HoldsUntil) _enough.TrySetResult();
            await _enough.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            Interlocked.Decrement(ref _now);
            return open.Contains((endpoint.Address.ToString(), endpoint.Port));
        }

        public async Task<Sighting?> IdentifyAsync(IPEndPoint endpoint, Func<Task> waitTurn, CancellationToken cancellationToken)
        {
            await waitTurn();
            Contacts.Enqueue(new(endpoint, IsReading: true, Clock.Now));
            return new(new(ServiceType.Ipp, endpoint.Port, null, DiscoveredService.NoText), [endpoint.Address]);
        }

        private void InterlockedMax(int value)
        {
            int seen;
            while (value > (seen = _most) && Interlocked.CompareExchange(ref _most, value, seen) != seen) { }
        }
    }
}
