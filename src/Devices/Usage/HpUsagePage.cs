using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace PrinterApp.Devices.Usage;

/// <summary>Reads the page of counters that HP printers keep (LEDM, ProductUsageDyn).</summary>
internal static class HpUsagePage
{
    /// <summary>The drops used to look after the print head. Measured on a real printer: they are counted in <see cref="AllDrops"/> too.</summary>
    private const string Upkeep = "serviceDropsCount";

    private const string LowInk = "OOISensorFiredDropsCount", Cartridges = "CumulativeConsumableCount";

    /// <summary>Everything that left the cartridge: large drops, small ones, and those of other makers.</summary>
    private static readonly string[] AllDrops = ["HPDropsCount", "LDWDropsCount", "nonHPDropsCount"];

    /// <summary>The page comes from the network: more than any real printer has.</summary>
    private const int MostCartridges = 16, MostCounters = 64;

    /// <summary>The two counts are not kept at the same instant. Beyond, they do not mean what is believed here.</summary>
    private const decimal LargestShare = 1.05m;

    private static readonly (string Name, string Color)[] Inks = [("Cyan", "#00FFFF"), ("Magenta", "#FF00FF"), ("Yellow", "#FFFF00")];

    public static PrinterUsage Read(ReadOnlyMemory<byte> page)
    {
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(page.ToArray()), new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            var root = XDocument.Load(reader).Root!;
            var printer = Inside(root, "PrinterSubunit").FirstOrDefault();
            var pages = printer?.Elements().FirstOrDefault(e => e.Name.LocalName == "TotalImpressions");
            CartridgeDrops[] drops = [.. Inside(root, "Consumable").Take(MostCartridges).Select(DropsOf).OfType<CartridgeDrops>()];
            return new(Number(pages) is { } number ? new(number, PageCounter.Hp) : null, [.. drops.Select(UpkeepOf)]) { Drops = drops };
        }
        catch (XmlException)
        {
            return PrinterUsage.Unknown;
        }
    }

    private static InkUpkeep UpkeepOf(CartridgeDrops drops) => new(drops.Colors, (int)Math.Min(100, Math.Round(100m * drops.Upkeep / drops.Total)));

    private static CartridgeDrops? DropsOf(XElement cartridge)
    {
        decimal upkeep = 0, total = 0;
        long? lowInk = null;
        foreach (var type in Inside(cartridge, "MarkingAgentCountType").Take(MostCounters))
        {
            var kind = type.Value.Trim();
            if (kind is not (Upkeep or LowInk) && !AllDrops.Contains(kind)) continue;
            // The number comes just before its kind.
            var drops = type.ElementsBeforeSelf().LastOrDefault() is { Name.LocalName: "MarkingAgentCount" } count ? Number(count) : null;
            if (kind == LowInk) lowInk = drops;
            else if (drops is null) return null;
            else if (kind == Upkeep) upkeep += drops.Value;
            else total += drops.Value;
        }
        // Counters left at zero say that nobody counts, not that nothing was used.
        if (upkeep <= 0 || total <= 0 || total > long.MaxValue || upkeep > total * LargestShare) return null;
        return new(ColorsOf(Inside(cartridge, "MarkerColor").FirstOrDefault()?.Value.Trim() ?? ""), (long)total, (long)upkeep, lowInk, Number(Inside(cartridge, Cartridges).FirstOrDefault()));
    }

    private static IReadOnlyList<string> ColorsOf(string name)
    {
        if (name == "Black") return ["#000000"];
        var rest = Inks.Aggregate(name, (left, ink) => left.Replace(ink.Name, "", StringComparison.Ordinal));
        // Something else is in the name: "LightCyan" is not cyan.
        return rest.Length > 0 ? [] : [.. Inks.Where(ink => name.Contains(ink.Name, StringComparison.Ordinal)).Select(ink => ink.Color)];
    }

    private static IEnumerable<XElement> Inside(XElement element, string name) => element.Descendants().Where(e => e.Name.LocalName == name);

    private static long? Number(XElement? element) =>
        long.TryParse(element?.Value, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out var number) ? number : null;
}
