using System.Net;
using System.Net.Sockets;
using PrinterApp.Discovery.Mdns;
using PrinterApp.Discovery.Probing;
using PrinterApp.PrinterSim.Announcing;

namespace PrinterApp.Discovery.Tests;

/// <summary>Real packets, from the loopback to the loopback.</summary>
public class MdnsAddressSourceTests
{
    private static readonly DnsName Type = DnsName.Parse("_ipp._tcp.local"), Host = DnsName.Parse("device.local");

    [Fact]
    public async Task Finds_what_the_device_announces_when_it_is_asked_directly()
    {
        AnnouncedService[] services =
        [
            new("Direct", "_ipp._tcp", [], 18631, new Dictionary<string, string> { ["ty"] = "Test 100", ["rp"] = "ipp/print" }),
            new("Direct", "_uscan._tcp", [], 18080, new Dictionary<string, string> { ["ty"] = "Test 100", ["rp"] = "eSCL" }),
        ];
        // A group of its own: the usual port is shared with the system, which could take the question.
        var port = FreePort();
        await using var announcer = new MdnsAnnouncer(services, isTerse: true, [new(IPAddress.Parse("239.255.57.41"), port)]);
        var device = Assert.Single(DeviceMerger.Merge(await FindUntilAsync(port, found => found.SelectMany(d => d.Services).Count() == services.Length)));
        Assert.Equal(("Direct", "Test 100"), (device.Name, device.Model));
        Assert.Equal([18631, 18080], device.Services.Select(s => s.Port));
        Assert.Equal([IPAddress.Loopback], device.Addresses);
    }

    [Fact]
    public async Task No_answer_is_not_an_error()
    {
        Assert.Empty(await FindAsync(FreePort()));
        using var silent = new FakeResponder(_ => []);
        Assert.Empty(await FindAsync(silent.Port));
        Assert.NotEmpty(silent.Questions);
    }

    [Fact]
    public async Task Only_the_address_that_was_asked_is_listened_to()
    {
        Assert.SkipWhen(OperatingSystem.IsMacOS(), "This system has a single loopback address.");
        using var stranger = new FakeResponder(_ => [Announce("Stranger")], from: IPAddress.Parse("127.0.0.2"));
        Assert.Empty(await FindAsync(stranger.Port));
        Assert.NotEmpty(stranger.Questions);
    }

    [Fact]
    public async Task A_service_on_another_host_is_ignored()
    {
        using var device = new FakeResponder(_ => [Announce("Elsewhere", "192.168.1.20")]);
        Assert.Empty(await FindAsync(device.Port));
    }

    [Fact]
    public async Task Broken_packets_do_not_stop_the_search()
    {
        byte[] notText = [.. Enumerable.Repeat((byte)0xFF, 63)];
        byte[] hostile = [0, 0, 0x84, 0, 0, 0, 0, 1, 0, 0, 0, 0, 4, .. "_ipp"u8, 4, .. "_tcp"u8, 5, .. "local"u8, 0, 0, 12, 0, 1, 0, 0, 0, 10, 0, 66, 63, .. notText, 0xC0, 12];
        using var device = new FakeResponder(q => q.Type == DnsRecordType.Ptr ? [[], [1, 2, 3], hostile, new byte[9500], Announce("Office")] : []);
        Assert.Equal("Office", Assert.Single((await FindAsync(device.Port)).Select(s => s.Name).Distinct()));
        // The name was asked for, exactly as it came.
        Assert.Contains(device.Questions, q => q.Name.Labels[0] == DnsLabel.Read(notText));
    }

    [Fact]
    public async Task Endless_names_do_not_make_endless_questions()
    {
        var count = 0;
        using var device = new FakeResponder(_ =>
            [DnsWriter.Write(new(0, IsResponse: true, [], [.. Enumerable.Range(0, 50).Select(_ => Pointer($"p{count++}"))]))]);
        await FindAsync(device.Port);
        var followUps = device.Questions.Count(q => q.Type != DnsRecordType.Ptr);
        Assert.InRange(followUps, 1, (int)(Duration / MdnsConversation.Pause) + 1);
    }

    private static TimeSpan Duration => TimeSpan.FromSeconds(1);

    private static async Task<List<Sighting>> FindAsync(int port)
    {
        var source = new MdnsAddressSource(new DeviceAddress("127.0.0.1"), new() { DirectPort = port, Duration = Duration, Interval = Duration / 2 });
        return await source.FindAsync(TestContext.Current.CancellationToken).ToListAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Stops at the answer: a busy machine may need more time than the silence the other tests wait for.</summary>
    private static async Task<List<Sighting>> FindUntilAsync(int port, Func<IReadOnlyList<DiscoveredDevice>, bool> isEnough)
    {
        var source = new MdnsAddressSource(new DeviceAddress("127.0.0.1"), new() { DirectPort = port, Duration = TimeSpan.FromSeconds(30), Interval = Duration / 2 });
        List<Sighting> sightings = [];
        await foreach (var sighting in source.FindAsync(TestContext.Current.CancellationToken))
        {
            sightings.Add(sighting);
            if (isEnough(DeviceMerger.Merge(sightings))) break;
        }
        return sightings;
    }

    private static int FreePort()
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)socket.LocalEndPoint!).Port;
    }

    private static DnsRecord Pointer(string name) => new(Type, DnsRecordType.Ptr, 10, new DnsPointer(new DnsName([name]).Under(Type)));

    private static byte[] Announce(string name, string address = "127.0.0.1")
    {
        var instance = new DnsName([name]).Under(Type);
        return DnsWriter.Write(new(0, IsResponse: true, [],
        [
            Pointer(name),
            new(instance, DnsRecordType.Srv, 10, new DnsService(0, 0, 631, Host)),
            new(instance, DnsRecordType.Txt, 10, new DnsText([])),
            new(Host, DnsRecordType.A, 10, new DnsAddress(IPAddress.Parse(address))),
        ]));
    }
}
