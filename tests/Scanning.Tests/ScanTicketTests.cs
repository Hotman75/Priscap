using System.Xml.Linq;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Scanning.Escl;

namespace PrinterApp.Scanning.Tests;

public class ScanTicketTests : ScanningTest
{
    [Fact]
    public async Task Asks_the_HP_for_what_it_accepted()
    {
        var ticket = await TicketAsync(Hp, new() { Color = ScanColor.Gray, Resolution = 75, Area = ScanArea.A4 }) with { Intent = "Preview" };
        var recorded = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Fixtures", "ScanSettings.request.xml"));

        using var written = new MemoryStream(EsclSettingsWriter.Write(ticket));
        var root = XDocument.Load(written).Root!;

        // The list of formats is the only addition.
        root.Elements().Single(e => e.Name.LocalName == "DocumentFormatExt").Remove();
        Assert.Equal(Texts(recorded.Root!), Texts(root));

        static IEnumerable<(XName, string)> Texts(XElement all) => all.Descendants().Where(e => !e.HasElements).Select(e => (e.Name, e.Value));
    }

    [Fact]
    public async Task Finds_the_sources_and_their_resolutions()
    {
        var hp = await CapabilitiesAsync(Hp);

        Assert.Equal([ScanSource.Glass, ScanSource.Feeder], ScanTicketBuilder.Sources(hp));
        Assert.Equal([75, 100, 200, 300, 600, 1200], ScanTicketBuilder.Resolutions(hp, ScanSource.Glass));
        Assert.Equal([75, 100, 200, 300, 600], ScanTicketBuilder.Resolutions(hp, ScanSource.Feeder));
        Assert.Empty(ScanTicketBuilder.Resolutions(hp, ScanSource.FeederTwoSided));
    }

    [Fact]
    public async Task Offers_only_the_colors_of_the_source()
    {
        var hp = await CapabilitiesAsync(Hp);

        Assert.Equal([ScanColor.Color, ScanColor.Gray], ScanTicketBuilder.Colors(hp, ScanSource.Glass).Order());
        Assert.Equal(2, ScanTicketBuilder.Colors(hp, ScanSource.Feeder).Count);
    }

    [Theory]
    [InlineData(300, 300)]
    [InlineData(150, 200)]
    [InlineData(5000, 1200)]
    public async Task Takes_the_closest_resolution(int wanted, int expected) =>
        Assert.Equal(expected, (await TicketAsync(Hp, new() { Resolution = wanted })).Settings.Resolution);

    [Fact]
    public async Task Scans_all_that_the_source_sees_unless_told_otherwise()
    {
        Assert.Equal(new(0, 0, 2550, 3508), (await TicketAsync(Hp, new())).Settings.Area);
        Assert.Equal(new(0, 0, 2550, 4200), (await TicketAsync(Hp, new() { Source = ScanSource.Feeder })).Settings.Area);
    }

    [Fact]
    public async Task Refuses_a_source_that_the_scanner_lacks() =>
        Assert.Null(ScanTicketBuilder.Build(new() { Source = ScanSource.FeederTwoSided }, await CapabilitiesAsync(Hp)));

    [Fact]
    public void Asks_a_scanner_that_tells_little_for_what_all_of_them_do()
    {
        var bare = new CapabilitySet([new(CapabilityIds.ScanSources, [ScanSource.Glass.CapabilityName()], CapabilitySource.Escl, CapabilityEvidence.Announced, DateTimeOffset.UnixEpoch)]);

        var ticket = ScanTicketBuilder.Build(new(), bare);

        Assert.Equal((ScanFormat.Jpeg, "RGB24", null, null, 300), (ticket?.Format, ticket?.ColorMode, ticket?.Intent, ticket?.Version, ticket?.Settings.Resolution));
    }

    [Theory]
    [InlineData(ScanSource.Glass, "Platen", null)]
    [InlineData(ScanSource.Feeder, "Feeder", "false")]
    [InlineData(ScanSource.FeederTwoSided, "Feeder", "true")]
    public void Names_the_source(ScanSource source, string expected, string? twoSided)
    {
        using var written = new MemoryStream(EsclSettingsWriter.Write(new(new() { Source = source }, ScanFormat.Jpeg, "RGB24", null, null)));
        var root = XDocument.Load(written).Root!;

        Assert.Equal((expected, twoSided, "2.0"), (Text("InputSource"), Text("Duplex"), Text("Version")));

        string? Text(string name) => root.Elements().SingleOrDefault(e => e.Name.LocalName == name)?.Value;
    }
}
