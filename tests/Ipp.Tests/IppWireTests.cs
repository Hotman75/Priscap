using System.Text;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Ipp.Tests;

public class IppWireTests
{
    /// <summary>The Print-Job example of RFC 8010, appendix A.1, written by hand.</summary>
    private static readonly byte[] RfcExample =
    [
        1, 1, 0, 2, 0, 0, 0, 1, 1,
        0x47, .. Block("attributes-charset"), .. Block("utf-8"),
        0x48, .. Block("attributes-natural-language"), .. Block("en-us"),
        0x45, .. Block("printer-uri"), .. Block("ipp://printer.example.com/ipp/print/pinetree"),
        0x42, .. Block("job-name"), .. Block("foobar"),
        0x22, .. Block("ipp-attribute-fidelity"), 0, 1, 1,
        2,
        0x21, .. Block("copies"), 0, 4, 0, 0, 0, 20,
        0x44, .. Block("sides"), .. Block("two-sided-long-edge"),
        3, .. "%!PDF"u8,
    ];

    [Fact]
    public void Reads_the_example_of_the_standard()
    {
        var message = IppReader.Read(RfcExample);
        Assert.Equal(new IppVersion(1, 1), message.Version);
        Assert.Equal((ushort)IppOperation.PrintJob, message.Code);
        Assert.Equal(1, message.RequestId);
        var operation = message.Group(IppTag.OperationAttributes);
        Assert.Equal("attributes-charset", operation.First().Name);
        Assert.Equal("foobar", operation["job-name"][0].AsText());
        Assert.True(operation["ipp-attribute-fidelity"][0].AsBoolean());
        Assert.Equal(20, message.Group(IppTag.JobAttributes)["copies"][0].AsInteger());
        Assert.Equal("%!PDF", Encoding.ASCII.GetString(message.Document.Span));
    }

    [Fact]
    public void Writes_the_same_bytes_back() => Assert.Equal(RfcExample, IppWriter.Write(IppReader.Read(RfcExample)));

    [Fact]
    public void Writes_nested_collections_as_the_standard_does()
    {
        var size = IppValue.Collection(new IppAttributes().Add("x-dimension", IppValue.Integer(21000)));
        var media = IppValue.Collection(new IppAttributes().Add("media-size", size).Add("media-type", IppValue.Keyword("a"), IppValue.Keyword("b")));
        byte[] expected =
        [
            2, 0, 0, 0, 0, 0, 0, 7, 2,
            0x34, .. Block("media-col"), 0, 0,
            0x4A, 0, 0, .. Block("media-size"),
            0x34, 0, 0, 0, 0,
            0x4A, 0, 0, .. Block("x-dimension"),
            0x21, 0, 0, 0, 4, 0, 0, 0x52, 0x08,
            0x37, 0, 0, 0, 0,
            0x4A, 0, 0, .. Block("media-type"),
            0x44, 0, 0, .. Block("a"),
            0x44, 0, 0, .. Block("b"),
            0x37, 0, 0, 0, 0,
            3,
        ];
        var written = IppWriter.Write(new(new(2, 0), 0, 7, [new(IppTag.JobAttributes, new IppAttributes().Add("media-col", media))]));
        Assert.Equal(expected, written);

        var read = IppReader.Read(written).Group(IppTag.JobAttributes)["media-col"][0].Members!;
        Assert.Equal(21000, read["media-size"][0].Members!["x-dimension"][0].AsInteger());
        Assert.Equal(["a", "b"], read["media-type"].Select(v => v.AsText()));
    }

    [Fact]
    public void Keeps_one_group_per_job()
    {
        IppGroup Job(int id) => new(IppTag.JobAttributes, new IppAttributes().Add("job-id", IppValue.Integer(id)));
        var message = IppReader.Read(IppWriter.Write(new(new(2, 0), 0, 1, [Job(1), Job(2)])));
        Assert.Equal([1, 2], message.GroupsOf(IppTag.JobAttributes).Select(j => j["job-id"][0].AsInteger()));
    }

    [Fact]
    public void Reads_every_kind_of_value()
    {
        Assert.Equal(new IppResolution(600, 300, true), IppValue.Resolution(600, 300).AsResolution());
        Assert.Equal(new IppRange(1, 99), IppValue.Range(1, 99).AsRange());
        Assert.Equal("été", IppValue.FromRaw(IppTag.NameWithLanguage, (byte[])[.. Block("fr"), .. Block("été")]).AsText());
        Assert.True(IppValue.OutOfBand(IppTag.NoValue).IsOutOfBand);
        Assert.Null(IppValue.Keyword("none").AsInteger());
        Assert.Null(IppValue.FromRaw(IppTag.Integer, new byte[] { 1 }).AsInteger());
        Assert.Null(IppValue.FromRaw(IppTag.TextWithLanguage, new byte[] { 0, 9, 1 }).AsText());
    }

    [Fact]
    public void Refuses_any_truncated_message()
    {
        var end = RfcExample.Length - "%!PDF".Length;
        for (var length = 0; length < end; length++)
            Assert.Throws<IppFormatException>(() => IppReader.Read(RfcExample.AsMemory(0, length)));
    }

    [Fact]
    public void Survives_random_damage()
    {
        var random = new Random(5740);
        for (var round = 0; round < 20_000; round++)
        {
            var damaged = (byte[])RfcExample.Clone();
            for (var i = 0; i < 3; i++) damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
            try { IppReader.Read(damaged); }
            catch (IppFormatException) { }
        }
    }

    [Fact]
    public void Refuses_endless_nesting()
    {
        List<byte> data = [2, 0, 0, 0, 0, 0, 0, 1, 2, 0x34, .. Block("a"), 0, 0];
        for (var i = 0; i < 5000; i++) data.AddRange([0x4A, 0, 0, 0, 1, (byte)'a', 0x34, 0, 0, 0, 0]);
        Assert.Throws<IppFormatException>(() => IppReader.Read(data.ToArray()));
    }

    private static byte[] Block(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return [(byte)(bytes.Length >> 8), (byte)bytes.Length, .. bytes];
    }
}
