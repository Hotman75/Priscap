using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using PrinterApp.Discovery.Mdns;
using PrinterApp.PrinterSim.Announcing;

namespace PrinterApp.Discovery.Tests;

/// <summary>Real packets, which never leave this machine.</summary>
public class MdnsLoopbackTests
{
    private const string FirstUuid = "5740aaaa-0000-0000-0000-000000000001", SecondUuid = "5740bbbb-0000-0000-0000-000000000002";

    private static readonly AnnouncedService[] Services =
    [
        Service("Simulated v1.0", "_ipp._tcp", 18631, FirstUuid, "ipp/print"),
        Service("Simulated v1.0", "_ipps._tcp", 18443, FirstUuid, "ipp/print"),
        Service("Simulated v1.0", "_uscan._tcp", 18080, FirstUuid, "eSCL"),
        Service("Simulated v1.0", "_pdl-datastream._tcp", 19100, FirstUuid, null),
        Service("Other", "_ipp._tcp", 28631, SecondUuid, "ipp/print"),
        Service("Other", "_uscans._tcp", 28443, SecondUuid, "eSCL"),
    ];

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Finds_the_simulated_devices(bool isTerse, bool overIPv6)
    {
        var link = MdnsLink.Loopback.SingleOrDefault(l => l.Address.AddressFamily == AddressFamily.InterNetworkV6 == overIPv6);
        Assert.SkipWhen(link is null, "This machine has no IPv6.");
        await using var announcer = new MdnsAnnouncer(Services, isTerse);
        var devices = await FindAsync([link]);

        Assert.Equal(2, devices.Count);
        var first = devices.Single(d => d.Uuid == Guid.Parse(FirstUuid));
        Assert.Equal(("Simulated v1.0", "Simulated model"), (first.Name, first.Model));
        Assert.Equal([ServiceType.Ipp, ServiceType.Ipps, ServiceType.Escl, ServiceType.RawPort], first.Services.Select(s => s.Type));
        Assert.Equal([18631, 18443, 18080, 19100], first.Services.Select(s => s.Port));
        Assert.Equal(["ipp/print", "ipp/print", "eSCL", null], first.Services.Select(s => s.Path));
        Assert.Equal([IPAddress.Loopback], first.Addresses);
        Assert.Equal(2, devices.Single(d => d.Uuid == Guid.Parse(SecondUuid)).Services.Count);
    }

    [Fact]
    public async Task The_announcer_is_bound_to_the_loopback_alone()
    {
        // A group nobody else uses, so that the list of the system shows who joined it.
        IPEndPoint[] groups = Socket.OSSupportsIPv6
            ? [new(IPAddress.Parse("239.255.57.40"), 45740), new(IPAddress.Parse("ff02::5740"), 45740)]
            : [new(IPAddress.Parse("239.255.57.40"), 45740)];
        await using var announcer = new MdnsAnnouncer(Services, isTerse: false, groups);

        foreach (var group in groups)
        {
            var joined = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.GetIPProperties().MulticastAddresses.Any(a => a.Address.GetAddressBytes().SequenceEqual(group.Address.GetAddressBytes())))
                .Select(n => n.NetworkInterfaceType);
            Assert.Equal([NetworkInterfaceType.Loopback], joined);
        }
        foreach (var socket in announcer.Sockets.Select(s => s.Socket))
        {
            Assert.True(IPAddress.IsLoopback(((IPEndPoint)socket.LocalEndPoint!).Address));
            var level = socket.AddressFamily == AddressFamily.InterNetwork ? SocketOptionLevel.IP : SocketOptionLevel.IPv6;
            var leaving = (int)socket.GetSocketOption(level, SocketOptionName.MulticastInterface)!;
            var expected = level == SocketOptionLevel.IP
                ? BitConverter.ToInt32(IPAddress.Loopback.GetAddressBytes())
                : NetworkInterface.IPv6LoopbackInterfaceIndex;
            Assert.Equal(expected, leaving);
        }
    }

    [Theory]
    [InlineData("192.0.2.1")]
    [InlineData("224.0.0.251")]
    public async Task The_announcer_refuses_to_send_anywhere_else(string destination)
    {
        using var socket = new MdnsLoopbackSocket(new(IPAddress.Parse("239.255.57.40"), 45741));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            socket.SendAsync([0], new(IPAddress.Parse(destination), 5353), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Stopping_early_stops_the_questions()
    {
        await using var announcer = new MdnsAnnouncer(Services);
        var source = new MdnsSource(MdnsOptions.LoopbackOnly with { Duration = TimeSpan.FromMinutes(5) });
        // Would last five minutes if leaving did not stop it.
        var stop = TestContext.Current.CancellationToken;
        var first = await source.FindAsync(stop).FirstAsync(stop).AsTask().WaitAsync(TimeSpan.FromSeconds(30), stop);
        Assert.NotEmpty(first.Addresses);
    }

    private static async Task<IReadOnlyList<DiscoveredDevice>> FindAsync(IReadOnlyList<MdnsLink> links)
    {
        // Leaves as soon as every service is there: a slow machine gets the time it needs.
        var source = new MdnsSource(new() { Links = links, Duration = TimeSpan.FromSeconds(30), Interval = TimeSpan.FromMilliseconds(700) });
        IReadOnlyList<DiscoveredDevice> devices = [];
        await foreach (var list in new DiscoverySession([source]).RunAsync(TestContext.Current.CancellationToken))
        {
            devices = [.. list.Where(d => d.Model == "Simulated model")]; // another simulator may be running
            if (devices.Sum(d => d.Services.Count) >= Services.Length && devices.All(d => d.Addresses.Count > 0)) break;
        }
        return devices;
    }

    private static AnnouncedService Service(string name, string type, int port, string uuid, string? path)
    {
        var text = new Dictionary<string, string> { ["txtvers"] = "1", ["ty"] = "Simulated model", ["UUID"] = uuid };
        if (path is not null) text["rp"] = path;
        return new(name, type, ["_universal"], port, text);
    }
}
