using System.Net;
using System.Net.Sockets;
using System.Text;
using PrinterApp.Discovery.Mdns;

namespace PrinterApp.Discovery.Tests;

public class ServiceResolverTests
{
    private static readonly DnsName Type = DnsName.Parse("_ipp._tcp.local"), Host = DnsName.Parse("hp01.local");
    private static readonly DnsName Instance = new DnsName(["Office"]).Under(Type);

    private readonly ServiceResolver _resolver = new(new MdnsLink(IPAddress.Parse("192.168.1.2"), 12, 24).Locate);

    [Fact]
    public void Asks_for_what_is_missing_once_per_round()
    {
        Assert.Equal(5, _resolver.StartRound().Count());
        Assert.Empty(Add(new DnsRecord(Type, DnsRecordType.Ptr, 10, new DnsPointer(Instance))));
        Assert.Equal([DnsRecordType.Txt, DnsRecordType.Srv], Asked().Select(q => q.Type));
        Assert.Empty(Asked());
        Assert.Empty(Add(Place(631)));
        Assert.Equal([DnsRecordType.A, DnsRecordType.Aaaa], Asked().Select(q => q.Type));
        _resolver.StartRound();
        Assert.Equal(3, Asked().Count);
        Assert.Empty(Add(Text("rp=/ipp/print", "ty=HP x64", "uuid=urn:uuid:11111111-2222-3333-4444-555555555555", "ty=ignored")));

        var found = Assert.Single(Add(Address("192.168.1.20")));
        Assert.Equal(("Office", "HP x64", "hp01.local"), (found.Name, found.Model, found.HostName));
        Assert.Equal(Guid.Parse("11111111-2222-3333-4444-555555555555"), found.Uuid);
        Assert.Equal((ServiceType.Ipp, 631, "ipp/print"), (found.Service.Type, found.Service.Port, found.Service.Path));
        Assert.Empty(Asked());
    }

    [Fact]
    public void Gives_a_service_again_only_when_it_changes()
    {
        DnsRecord[] all = [new(Type, DnsRecordType.Ptr, 10, new DnsPointer(Instance)), Place(631), Text("ty=a"), Address("192.168.1.20")];
        Assert.Single(Add(all));
        Assert.Empty(Add(all));
        Assert.Equal(2, Assert.Single(Add(Address("fe80::1"))).Addresses.Count);
        Assert.Equal(632, Assert.Single(Add(Place(632))).Service.Port);
    }

    [Fact]
    public void Link_local_addresses_keep_their_interface()
    {
        var found = Assert.Single(Add(new DnsRecord(Type, DnsRecordType.Ptr, 10, new DnsPointer(Instance)), Place(631), Text(), Address("fe80::1")));
        Assert.Equal(12, found.Addresses[0].ScopeId);
    }

    [Fact]
    public void Ignores_what_is_withdrawn_or_of_another_kind()
    {
        var web = DnsName.Parse("_http._tcp.local");
        Assert.Empty(Add(
            new(web, DnsRecordType.Ptr, 10, new DnsPointer(new DnsName(["Web"]).Under(web))),
            new(Type, DnsRecordType.Ptr, 10, new DnsPointer(new DnsName(["Web"]).Under(web))),
            new(Type, DnsRecordType.Ptr, 0, new DnsPointer(Instance)),
            Address("224.0.0.251"), Address("0.0.0.0")));
        Assert.Empty(Asked());
    }

    [Fact]
    public void Never_asks_an_endless_list_and_ends_up_asking_everything_it_keeps()
    {
        for (var i = 0; i < 5000; i++) Add(new DnsRecord(Type, DnsRecordType.Ptr, 10, new DnsPointer(new DnsName([$"p{i}"]).Under(Type))));
        var all = new HashSet<DnsQuestion>();
        for (var round = 0; round < 100; round++)
        {
            _resolver.StartRound();
            var asked = Asked();
            Assert.Equal(ServiceResolver.MaximumQuestionsPerRound, asked.Count);
            all.UnionWith(asked);
        }
        Assert.Equal(2000, all.Count); // the place and the text of the 1000 names it keeps
    }

    [Fact]
    public void Keeps_only_the_addresses_that_lead_to_the_device()
    {
        var found = Assert.Single(Add(
            new(Type, DnsRecordType.Ptr, 10, new DnsPointer(Instance)), Place(631), Text(),
            Address("127.0.0.1"), Address("::1"), Address("::ffff:127.0.0.1"), Address("0.0.0.0"), Address("::"),
            Address("255.255.255.255"), Address("224.0.0.251"), Address("ff02::fb"), Address("8.8.8.8"), Address("2001:db8::1"),
            Address("192.168.1.20"), Address("10.1.2.3"), Address("fd00::20")));
        Assert.Equal(["10.1.2.3", "192.168.1.20", "fd00::20"], found.Addresses.Select(a => a.ToString()).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_public_address_is_kept_on_its_own_network()
    {
        var link = new MdnsLink(IPAddress.Parse("192.168.1.2"), 12, 24) { Networks = [IPNetwork.Parse("192.168.1.0/24"), IPNetwork.Parse("2001:db8::/64")] };
        Assert.NotNull(link.Locate(IPAddress.Parse("2001:db8::1")));
        Assert.Null(link.Locate(IPAddress.Parse("2001:db8:0:1::1")));
    }

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("::1", true)]
    [InlineData("192.168.1.20", false)]
    [InlineData("fe80::1", false)]
    public void On_the_loopback_only_this_machine_is_kept(string address, bool expected) =>
        Assert.All(MdnsLink.Loopback, l => Assert.Equal(expected, l.Locate(IPAddress.Parse(address)) is not null));

    [Theory]
    [InlineData("192.168.1.77", true)]
    [InlineData("192.168.2.77", false)]
    [InlineData("127.0.0.1", false)]
    [InlineData("8.8.8.8", false)]
    public void Only_neighbours_are_listened_to(string sender, bool expected) =>
        Assert.Equal(expected, new MdnsLink(IPAddress.Parse("192.168.1.2"), 1, 24).Reaches(IPAddress.Parse(sender)));

    private List<DnsQuestion> Asked()
    {
        var asked = new List<DnsQuestion>();
        while (_resolver.Next() is { } question) asked.Add(question);
        return asked;
    }

    private IReadOnlyList<Sighting> Add(params DnsRecord[] records) => _resolver.Add(new(0, true, [], records));

    private static DnsRecord Place(ushort port) => new(Instance, DnsRecordType.Srv, 10, new DnsService(0, 0, port, Host));

    private static DnsRecord Address(string text)
    {
        var address = IPAddress.Parse(text);
        return new(Host, address.AddressFamily == AddressFamily.InterNetwork ? DnsRecordType.A : DnsRecordType.Aaaa, 10, new DnsAddress(address));
    }

    private static DnsRecord Text(params string[] pairs) =>
        new(Instance, DnsRecordType.Txt, 10, new DnsText([.. pairs.Select(p => (ReadOnlyMemory<byte>)Encoding.UTF8.GetBytes(p))]));
}
