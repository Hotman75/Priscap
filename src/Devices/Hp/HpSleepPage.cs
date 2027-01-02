using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using PrinterApp.Devices.Settings;

namespace PrinterApp.Devices.Hp;

/// <summary>Reads the delay before an HP printer goes to sleep, and the delays it allows (LEDM, ProductConfig).</summary>
internal static partial class HpSleepPage
{
    public const string Path = "/DevMgmt/ProductConfigDyn.xml", CapabilitiesPath = "/DevMgmt/ProductConfigCap.xml";

    private const string Delay = "PowerSaveTimeout", Support = "PowerSaveTimerSupport", Written = "TimeStamp";

    /// <summary>The models on which the change was recorded and checked. Another one may announce it, and take it otherwise.</summary>
    private static readonly string[] Proven = ["Officejet 5740"];

    public static bool IsProvenOn(string? model) =>
        HpPageReader.IsHp(model) && Proven.Any(p => model!.Contains(p, StringComparison.OrdinalIgnoreCase));

    /// <returns>In minutes, the shortest first; empty when the printer does not let it be changed.</returns>
    public static IReadOnlyList<int> Choices(ReadOnlyMemory<byte> capabilities) => HpXml.Load(capabilities) is not { } root ? [] :
        [.. root.Descendants().Where(e => e.Name.LocalName == Support && e.Attribute("access")?.Value == "readWrite")
            .SelectMany(Delays).Select(e => InMinutes().Match(e.Value.Trim())).Where(m => m.Success)
            .Select(m => int.Parse(m.Groups["count"].Value, CultureInfo.InvariantCulture)).Where(m => m > 0).Distinct().Order()];

    /// <summary>Null when the page does not tell it, or not clearly.</summary>
    public static int? MinutesOf(ReadOnlyMemory<byte> page) =>
        HpSettingsPages.Read(Path, page).FirstOrDefault(s => s.Kind == SettingKind.Sleep)?.Minutes;

    /// <summary>The two pages differ at most by this delay and by when they were written.</summary>
    public static bool IsSameApartFrom(ReadOnlyMemory<byte> before, ReadOnlyMemory<byte> after) =>
        HpXml.Load(before) is { } one && HpXml.Load(after) is { } other && XNode.DeepEquals(Without(one), Without(other));

    private static XElement Without(XElement root)
    {
        root.Descendants().Where(e => e.Name.LocalName is Delay or Written).ToList().ForEach(e => e.Remove());
        return root;
    }

    private static IEnumerable<XElement> Delays(XElement support) => support.Elements().Where(e => e.Name.LocalName == Delay);

    /// <summary>The only form that was recorded: a delay written otherwise is not offered.</summary>
    [GeneratedRegex("^(?<count>[0-9]{1,3})minutes$", RegexOptions.CultureInvariant)]
    private static partial Regex InMinutes();
}
