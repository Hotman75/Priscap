using System.Xml.Linq;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Devices.Capabilities;

/// <summary>Turns the eSCL description of a scanner into capabilities.</summary>
internal static class EsclCapabilities
{
    private static readonly (string Source, string Element)[] Sources =
    [
        ("glass", "PlatenInputCaps"),
        ("feeder", "AdfSimplexInputCaps"),
        ("feeder-two-sided", "AdfDuplexInputCaps"),
    ];

    /// <returns>Null when this is not the description of a scanner.</returns>
    public static IReadOnlyList<Capability>? Read(ReadOnlyMemory<byte> xml, DateTimeOffset seenAt)
    {
        if (DeviceXml.Load(xml, "ScannerCapabilities") is not { } root) return null;
        var writer = new CapabilityWriter(CapabilitySource.Escl, seenAt, firmware: null);
        var present = Sources.Select(s => (s.Source, Caps: root.Named(s.Element).FirstOrDefault())).Where(s => s.Caps is not null).ToList();
        writer.Add(CapabilityIds.ScanVersion, [Text(root, "Version")]);
        writer.Add(CapabilityIds.ScanSources, present.Select(s => s.Source));
        writer.Add(CapabilityIds.ScanFeederCapacity, Texts(root, "FeederCapacity"));
        foreach (var (source, caps) in present) Read(writer, source, caps!);
        return writer.Capabilities;
    }

    private static void Read(CapabilityWriter writer, string source, XElement caps)
    {
        writer.Add(CapabilityIds.ScanResolutions(source), [.. caps.Named("DiscreteResolution").Select(r => Pair(r, "XResolution", "YResolution")), .. Ranges(caps)]);
        writer.Add(CapabilityIds.ScanColorModes(source), Texts(caps, "ColorMode"));
        writer.Add(CapabilityIds.ScanFormats(source), [.. Texts(caps, "DocumentFormat"), .. Texts(caps, "DocumentFormatExt")]);
        writer.Add(CapabilityIds.ScanIntents(source), Texts(caps, "Intent"));
        writer.Add(CapabilityIds.ScanArea(source), [Pair(caps, "MaxWidth", "MaxHeight")]);
    }

    /// <summary>Some scanners take any resolution between two limits.</summary>
    private static IEnumerable<string?> Ranges(XElement caps) =>
        caps.Named("XResolutionRange").Select(r => (Min: Text(r, "Min"), Max: Text(r, "Max"))).Where(r => r is { Min: not null, Max: not null }).Select(r => $"{r.Min}-{r.Max}");

    private static string? Pair(XElement element, string x, string y) =>
        Text(element, x) is { } first && Text(element, y) is { } second ? $"{first}x{second}" : null;

    private static string? Text(XElement element, string name) => element.Child(name)?.Value.Trim();

    private static IEnumerable<string> Texts(XElement element, string name) => element.Named(name).Select(e => e.Value.Trim());
}
