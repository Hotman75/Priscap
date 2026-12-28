using System.Buffers.Binary;
using PrinterApp.Devices.Pictures;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.PrinterSim.Tests;

namespace PrinterApp.Devices.Tests;

public sealed class PictureTests : SimulatorTest
{
    [Fact]
    public async Task The_largest_picture_of_the_printer_is_kept()
    {
        var address = Simulator.Devices.Single(d => d.Name == "hp").Address;
        IReadOnlyList<DiscoveredDevice> found = [];
        await foreach (var devices in new DiscoverySession([new AddressSource(new(address.Host, address.Port))], (_, _) => { }).RunAsync(Cancel)) found = devices;
        var picture = await new PrinterPictureReader(address.Host, Assert.Single(found).Services).ReadAsync(Cancel);
        Assert.Equal((512, 512), PngHeader.Read(picture!.Value.Span));
    }

    /// <summary>Announced by the device: it must not send this computer elsewhere.</summary>
    [Theory]
    [InlineData("http://elsewhere.example/a.png?b=1", "http://192.0.2.10/a.png?b=1")]
    [InlineData("https://user:secret@elsewhere.example:444/a.png", "https://192.0.2.10:444/a.png")]
    [InlineData("file:///C:/a.png", null)]
    [InlineData("a.png", null)]
    [InlineData(null, null)]
    public void Only_the_printer_is_asked(string? announced, string? asked) =>
        Assert.Equal(asked, PrinterPictureReader.OnDevice("192.0.2.10", announced)?.ToString());

    [Fact]
    public void What_is_not_a_picture_has_no_size()
    {
        Assert.Null(PngHeader.Read([]));
        Assert.Null(PngHeader.Read("<html>Not found, or something longer than a header</html>"u8));
        byte[] header = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, .. "IHDR"u8, 0, 0, 0, 0, 0, 0, 0, 0, 8, 2, 0, 0, 0];
        Assert.Null(PngHeader.Read(header));
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(16), 3);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(20), 4);
        Assert.Equal((3, 4), PngHeader.Read(header));
    }
}
