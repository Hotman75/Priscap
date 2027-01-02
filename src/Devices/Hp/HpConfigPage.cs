using System.Xml.Linq;

namespace PrinterApp.Devices.Hp;

/// <summary>The page where an HP printer keeps its own settings, and the one that says which values it allows (LEDM, ProductConfig).</summary>
internal static class HpConfigPage
{
    public const string Path = "/DevMgmt/ProductConfigDyn.xml", CapabilitiesPath = "/DevMgmt/ProductConfigCap.xml";

    private const string Written = "TimeStamp";

    /// <summary>The models on which the changes were recorded and checked. Another one may announce them, and take them otherwise.</summary>
    private static readonly string[] Proven = ["Officejet 5740"];

    public static bool IsProvenOn(string? model) =>
        HpPageReader.IsHp(model) && Proven.Any(p => model!.Contains(p, StringComparison.OrdinalIgnoreCase));

    /// <param name="support">The element that says whether the setting can be changed, and to what.</param>
    /// <param name="name">The element of the setting itself.</param>
    /// <returns>As the printer writes them; empty when it does not let the setting be changed.</returns>
    public static IEnumerable<string> Allowed(ReadOnlyMemory<byte> capabilities, string support, string name) => HpXml.Load(capabilities) is not { } root ? [] :
        root.Descendants().Where(e => e.Name.LocalName == support && e.Attribute("access")?.Value == "readWrite")
            .SelectMany(e => e.Elements()).Where(e => e.Name.LocalName == name).Select(e => e.Value.Trim());

    /// <summary>The two pages differ at most by this setting and by when they were written.</summary>
    public static bool IsSameApartFrom(string name, ReadOnlyMemory<byte> before, ReadOnlyMemory<byte> after) =>
        HpXml.Load(before) is { } one && HpXml.Load(after) is { } other && XNode.DeepEquals(Without(name, one), Without(name, other));

    private static XElement Without(string name, XElement root)
    {
        root.Descendants().Where(e => e.Name.LocalName == name || e.Name.LocalName == Written).ToList().ForEach(e => e.Remove());
        return root;
    }
}
