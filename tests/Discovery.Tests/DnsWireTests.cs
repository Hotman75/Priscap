using System.Net;
using System.Text;
using PrinterApp.Discovery.Mdns;

namespace PrinterApp.Discovery.Tests;

public class DnsWireTests
{
    /// <summary>An answer as printers write it: "_ipp._tcp.local" at 12, "local" at 22, the instance at 39, the host at 73.</summary>
    private static readonly byte[] Answer =
    [
        0, 0, 0x84, 0, 0, 0, 0, 1, 0, 0, 0, 4,
        .. Label("_ipp"), .. Label("_tcp"), .. Label("local"), 0, 0, 12, 0, 1, 0, 0, 0, 10, 0, 12, .. Label("HP v1.5 x"), 0xC0, 12,
        0xC0, 39, 0, 33, 0x80, 1, 0, 0, 0, 10, 0, 13, 0, 0, 0, 0, 0x02, 0x77, .. Label("hp01"), 0xC0, 22,
        0xC0, 39, 0, 16, 0x80, 1, 0, 0, 0, 10, 0, 23, .. Label("rp=ipp/print"), .. Label("ty=HP x64"),
        0xC0, 69, 0, 1, 0x80, 1, 0, 0, 0, 10, 0, 4, 192, 168, 1, 20,
        0xC0, 69, 0, 47, 0x80, 1, 0, 0, 0, 10, 0, 3, 1, 2, 3,
    ];

    [Fact]
    public void Reads_compressed_names_and_every_useful_record()
    {
        var message = DnsReader.Read(Answer);
        Assert.True(message.IsResponse);
        Assert.Equal(5, message.Records.Count);
        var instance = Assert.IsType<DnsPointer>(message.Records[0].Data).Target;
        Assert.Equal(["HP v1.5 x", "_ipp", "_tcp", "local"], instance.Labels);
        var place = Assert.IsType<DnsService>(message.Records[1].Data);
        Assert.Equal(instance, message.Records[1].Name);
        Assert.Equal((631, "hp01.local"), (place.Port, place.Target.ToString()));
        Assert.Equal(["rp=ipp/print", "ty=HP x64"], Assert.IsType<DnsText>(message.Records[2].Data).Strings.Select(s => Encoding.UTF8.GetString(s.Span)));
        Assert.Equal(place.Target, message.Records[3].Name);
        Assert.Equal(IPAddress.Parse("192.168.1.20"), Assert.IsType<DnsAddress>(message.Records[3].Data).Address);
        Assert.IsType<DnsUnknown>(message.Records[4].Data);
    }

    [Fact]
    public void Reads_back_what_it_writes()
    {
        var name = DnsName.Parse("printer.local");
        DnsRecord[] records =
        [
            new(name, DnsRecordType.Aaaa, 10, new DnsAddress(IPAddress.Parse("fe80::1"))),
            new(name, DnsRecordType.Srv, 10, new DnsService(1, 2, 631, name)),
            new(name, DnsRecordType.Txt, 10, new DnsText([])),
        ];
        var read = DnsReader.Read(DnsWriter.Write(new(7, true, [new(name, DnsRecordType.Any)], records)));
        Assert.Equal((7, true), (read.Id, read.IsResponse));
        Assert.Equal(new DnsQuestion(name, DnsRecordType.Any), Assert.Single(read.Questions));
        Assert.Equal(records.Take(2), read.Records.Take(2));
        Assert.Empty(Assert.IsType<DnsText>(read.Records[2].Data).Strings);
    }

    [Fact]
    public void A_name_that_is_not_text_is_asked_for_unchanged()
    {
        // Cut in the middle of a character, then nothing but invalid bytes: three times longer if they were replaced.
        byte[][] labels = [[.. "Bureau \u00E9"u8, 0xC3], [.. Enumerable.Repeat((byte)0xFF, 63)], [.. "\uFFFD \U0001F5A8"u8], [0xED, 0xB2, 0x80]];
        foreach (var label in labels)
        {
            byte[] packet = [0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, (byte)label.Length, .. label, 0, 0, 16, 0, 1];
            var message = DnsReader.Read(packet);
            Assert.Equal(packet, DnsWriter.Write(message));
            var shown = message.Questions[0].Name.ToString();
            Assert.Equal(shown, Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(shown)));
        }
    }

    [Fact]
    public void Names_ignore_case_and_keep_their_dots()
    {
        Assert.Equal(DnsName.Parse("_IPP._tcp.local"), DnsName.Parse("_ipp._TCP.local"));
        Assert.NotEqual(new DnsName(["a.b"]), new DnsName(["a", "b"]));
        Assert.True(new DnsName(["a.b"]).Under(DnsName.Parse("_ipp._tcp.local")).IsUnder(DnsName.Parse("_ipp._tcp.local")));
        Assert.False(DnsName.Parse("_ipp._tcp.local").IsUnder(DnsName.Parse("_ipp._tcp.local")));
    }

    [Theory]
    [InlineData(new byte[] { 0xC0, 12 })] // points to itself
    [InlineData(new byte[] { 0xC0, 14, 0xC0, 12 })] // two names point to each other
    [InlineData(new byte[] { 1, 97, 0xC0, 12 })] // the start of the name being read
    [InlineData(new byte[] { 0xC0, 200 })]
    [InlineData(new byte[] { 0x40, 1 })]
    [InlineData(new byte[] { 5, 97 })]
    public void Refuses_names_that_never_end(byte[] name) => Refuses([0, 0, 0x84, 0, 0, 1, 0, 0, 0, 0, 0, 0, .. name, 0, 12, 0, 1]);

    [Fact]
    public void Refuses_a_name_grown_by_pointers()
    {
        // Each question adds a label to the previous name: short on the wire, endless once read.
        List<byte> packet = [0, 0, 0, 0, 0, 100, 0, 0, 0, 0, 0, 0, .. Label("abcdefg"), 0, 0, 12, 0, 1];
        var previous = 12;
        for (var i = 1; i < 100; i++)
        {
            var start = packet.Count;
            packet.AddRange([.. Label("abcdefg"), (byte)(0xC0 | (previous >> 8)), (byte)previous, 0, 12, 0, 1]);
            previous = start;
        }
        Refuses([.. packet]);
    }

    [Fact]
    public void Refuses_wrong_lengths_and_other_operations()
    {
        Refuses(new byte[DnsMessage.MaximumLength + 1]);
        Refuses([0, 0, 0x84, 3, 0, 0, 0, 0, 0, 0, 0, 0]); // an error
        Refuses([0, 0, 0x84, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0, 0, 0, 1, 0, 3, 1, 2, 3]); // an address of 3 bytes
        Refuses([0, 0, 0x84, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 12, 0, 1, 0, 0, 0, 1, 0, 3, 0, 0, 0]); // a pointer shorter than said
        Refuses([0, 0, 0x84, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 16, 0, 1, 0, 0, 0, 1, 0, 2, 5, 1]); // a text cut short
    }

    [Fact]
    public void Refuses_any_truncated_message()
    {
        for (var length = 0; length < Answer.Length; length++) Refuses(Answer[..length]);
    }

    [Fact]
    public void Survives_random_damage()
    {
        var random = new Random(5353);
        for (var round = 0; round < 50_000; round++)
        {
            var damaged = (byte[])Answer.Clone();
            for (var i = 0; i < 3; i++) damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
            Survives(damaged);
            var noise = new byte[random.Next(200)];
            random.NextBytes(noise);
            if (noise.Length > 3) (noise[2], noise[3]) = (0x84, 0);
            Survives(noise);
        }
    }

    private static void Survives(byte[] packet)
    {
        try
        {
            var resolver = new ServiceResolver(MdnsLink.Loopback[0].Locate);
            resolver.Add(DnsReader.Read(packet));
            while (resolver.Next() is { } question) DnsWriter.Write(new(0, IsResponse: false, [question], []));
        }
        catch (DnsFormatException) { }
    }

    private static void Refuses(byte[] packet) => Assert.Throws<DnsFormatException>(() => DnsReader.Read(packet));

    private static byte[] Label(string text) => [(byte)text.Length, .. Encoding.ASCII.GetBytes(text)];
}
