using System.Collections.Frozen;
using System.Globalization;
using System.Xml.Linq;

namespace PrinterApp.PrinterSim.Scanning;

/// <summary>What the glass or the feeder can do. Lengths are in 1/300 of an inch.</summary>
internal sealed record ScanSource(
    int MinimumWidth, int MaximumWidth, int MinimumHeight, int MaximumHeight,
    FrozenSet<string> ColorModes, FrozenSet<string> Formats, FrozenSet<int> Resolutions)
{
    public const string Glass = "Platen", Feeder = "Feeder";

    /// <summary>The sources in the capabilities of a scanner, by the name a client gives them.</summary>
    public static IReadOnlyDictionary<string, ScanSource> ReadAll(ReadOnlyMemory<byte> capabilities)
    {
        var root = EsclXml.Parse(capabilities);
        var sources = new Dictionary<string, ScanSource>();
        foreach (var (name, block) in new[] { (Glass, "PlatenInputCaps"), (Feeder, "AdfSimplexInputCaps") })
        {
            if (root.All(block).FirstOrDefault() is { } element) sources[name] = Read(element);
        }
        return sources;
    }

    private static ScanSource Read(XElement element)
    {
        return new(Limit("MinWidth"), Limit("MaxWidth"), Limit("MinHeight"), Limit("MaxHeight"),
            Texts("ColorMode").ToFrozenSet(), Texts("DocumentFormat").Concat(Texts("DocumentFormatExt")).ToFrozenSet(),
            Texts("XResolution").Select(Number).ToFrozenSet());

        int Limit(string name) => Number(element.Text(name)!);
        IEnumerable<string> Texts(string name) => element.All(name).Select(e => e.Value.Trim());
    }

    private static int Number(string text) => int.Parse(text, CultureInfo.InvariantCulture);
}
