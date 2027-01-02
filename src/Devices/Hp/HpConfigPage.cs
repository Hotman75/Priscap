using System.Xml.Linq;

namespace PrinterApp.Devices.Hp;

/// <summary>The page where an HP printer keeps its own settings, and the one that says which values it allows (LEDM, ProductConfig).</summary>
internal static class HpConfigPage
{
    public const string Path = "/DevMgmt/ProductConfigDyn.xml", CapabilitiesPath = "/DevMgmt/ProductConfigCap.xml";

    /// <summary>What the printer measures by itself, which moves at any time: when the page was written, and its free memory.</summary>
    private static readonly string[] Measures = ["TimeStamp", "AvailableMemory"];

    /// <summary>The models on which the changes were recorded and checked. Another one may announce them, and take them otherwise.</summary>
    private static readonly string[] Proven = ["Officejet 5740"];

    public static bool IsProvenOn(string? model) =>
        HpPageReader.IsHp(model) && Proven.Any(p => model!.Contains(p, StringComparison.OrdinalIgnoreCase));

    /// <param name="support">The element that says whether the setting can be changed, and to what.</param>
    /// <param name="name">The element of the setting itself.</param>
    /// <returns>As the printer writes them; empty when it does not let the setting be changed.</returns>
    public static IEnumerable<string> Allowed(ReadOnlyMemory<byte> capabilities, string support, string name) => HpXml.Load(capabilities) is not { } root ? [] :
        Values(root.Descendants().Where(e => e.Name.LocalName == support && IsWritable(e)), name);

    /// <summary>For a setting whose values are written apart from the right to change it.</summary>
    /// <param name="support">The element that says whether the setting can be changed.</param>
    public static bool CanChange(ReadOnlyMemory<byte> capabilities, string support) =>
        HpXml.Load(capabilities) is { } root && root.Descendants().Any(e => e.Name.LocalName == support && IsWritable(e));

    /// <param name="list">The element that holds the values.</param>
    public static IEnumerable<string> Listed(ReadOnlyMemory<byte> capabilities, string list, string name) => HpXml.Load(capabilities) is not { } root ? [] :
        Values(root.Descendants().Where(e => e.Name.LocalName == list), name);

    /// <summary>The two pages differ at most by these elements and by what the printer measures.</summary>
    public static bool IsSameApartFrom(IReadOnlyList<string> names, ReadOnlyMemory<byte> before, ReadOnlyMemory<byte> after) =>
        HpXml.Load(before) is { } one && HpXml.Load(after) is { } other && XNode.DeepEquals(Without(names, one), Without(names, other));

    private static bool IsWritable(XElement support) => support.Attribute("access")?.Value == "readWrite";

    private static IEnumerable<string> Values(IEnumerable<XElement> holders, string name) =>
        holders.Elements().Where(e => e.Name.LocalName == name).Select(e => e.Value.Trim());

    private static XElement Without(IReadOnlyList<string> names, XElement root)
    {
        root.Descendants().Where(e => names.Contains(e.Name.LocalName) || Measures.Contains(e.Name.LocalName)).ToList().ForEach(e => e.Remove());
        return root;
    }
}
