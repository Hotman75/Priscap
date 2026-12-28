using System.Net;
using System.Runtime.CompilerServices;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Discovery.Tests;

public class KnownHostsSourceTests
{
    [Fact]
    public async Task Asks_each_known_printer_once_and_leaves_out_those_that_do_not_answer()
    {
        var asked = new List<string>();
        var found = await FindAsync(["10.0.0.5", "10.0.0.6", "10.0.0.5"], asked);
        Assert.Equal(["10.0.0.5", "10.0.0.6"], asked.Order());
        Assert.Equal("10.0.0.5", Assert.Single(found).Name);
    }

    [Fact]
    public async Task Never_asks_an_address_of_the_Internet()
    {
        var asked = new List<string>();
        Assert.Empty(await FindAsync(["8.8.8.8", "2001:4860:4860::8888"], asked));
        Assert.Empty(asked);
    }

    [Fact]
    public async Task Asks_a_full_address_at_its_own_port_and_path()
    {
        var asked = new List<string>();
        await FindAsync(["ipp://10.0.0.5:8631/printers/Office"], asked);
        Assert.Equal(["10.0.0.5:8631/printers/Office"], asked);
    }

    private static async Task<List<Sighting>> FindAsync(string[] hosts, List<string> asked)
    {
        var source = new KnownHostsSource(() => hosts, address =>
        {
            lock (asked) asked.Add(address.Port is null ? address.Host : $"{address.Host}:{address.Port}/{address.Path}");
            return new OnlyFive(address.Host);
        });
        var found = new List<Sighting>();
        await foreach (var sighting in source.FindAsync(TestContext.Current.CancellationToken)) found.Add(sighting);
        return found;
    }

    private sealed class OnlyFive(string host) : IDiscoverySource
    {
        public async IAsyncEnumerable<Sighting> FindAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            if (host != "10.0.0.5") throw new DiscoveryException(DiscoveryError.NoAnswer);
            yield return new(new(ServiceType.Ipp, 631, "ipp/print", DiscoveredService.NoText), [IPAddress.Parse(host)]) { Name = host };
        }
    }
}
