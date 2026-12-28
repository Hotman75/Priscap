using System.Net;
using System.Runtime.CompilerServices;

namespace PrinterApp.Discovery.Tests;

public class DiscoverySessionTests
{
    [Fact]
    public async Task A_source_that_fails_does_not_stop_the_others()
    {
        var failing = new FakeSource(0, new InvalidOperationException("broken"));
        var failures = new List<(IDiscoverySource, string)>();
        var session = new DiscoverySession([failing, new FakeSource(2)], (s, e) => failures.Add((s, e.Message)));
        IReadOnlyList<DiscoveredDevice> last = [];
        await foreach (var devices in session.RunAsync(TestContext.Current.CancellationToken)) last = devices;
        Assert.Equal(2, last.Count);
        Assert.Equal([(failing, "broken")], failures);
    }

    [Fact]
    public async Task The_latest_place_of_a_service_replaces_the_former()
    {
        static Sighting At(int port, object? key) => new(new(ServiceType.Ipp, port, null, DiscoveredService.NoText), [IPAddress.Loopback]) { Key = key };
        Assert.Equal([632], await PortsAsync(At(631, "office"), At(632, "office")));
        Assert.Equal([631, 632], await PortsAsync(At(631, "office"), At(632, "other")));
        Assert.Equal([631, 632], await PortsAsync(At(631, null), At(632, null)));
    }

    [Fact]
    public void A_talkative_source_neither_fills_the_memory_nor_hides_the_others()
    {
        var log = new SightingLog();
        static Sighting Numbered(int i) => new(new(ServiceType.Ipp, 631, null, DiscoveredService.NoText), [new IPAddress(i)]);
        for (var i = 1; i <= 5000; i++) Assert.Equal(i <= SightingLog.MaximumPerSource, log.Add(0, Numbered(i)));
        Assert.True(log.Add(0, Numbered(1)));
        Assert.True(log.Add(1, Numbered(1)));
        Assert.Equal(SightingLog.MaximumPerSource + 1, log.Sightings.Count);
    }

    [Fact]
    public async Task A_cancellation_reaches_the_caller()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in new DiscoverySession([new FakeSource(1, isEndless: true)]).RunAsync(stop.Token)) await stop.CancelAsync();
        });
    }

    private static async Task<IEnumerable<int>> PortsAsync(params Sighting[] sightings)
    {
        IReadOnlyList<DiscoveredDevice> last = [];
        await foreach (var devices in new DiscoverySession([new GivenSource(sightings)]).RunAsync(TestContext.Current.CancellationToken)) last = devices;
        return last.SelectMany(d => d.Services).Select(s => s.Port);
    }

    private sealed class GivenSource(Sighting[] sightings) : IDiscoverySource
    {
        public IAsyncEnumerable<Sighting> FindAsync(CancellationToken cancellationToken = default) => sightings.ToAsyncEnumerable();
    }

    private sealed class FakeSource(int count, Exception? failure = null, bool isEndless = false) : IDiscoverySource
    {
        public async IAsyncEnumerable<Sighting> FindAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            for (var i = 1; i <= count; i++)
                yield return new(new(ServiceType.Ipp, 631, null, DiscoveredService.NoText), [new IPAddress([10, 0, 0, (byte)i])]);
            if (isEndless) await Task.Delay(Timeout.Infinite, cancellationToken);
            if (failure is not null) throw failure;
        }
    }
}
