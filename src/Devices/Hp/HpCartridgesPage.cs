using System.Xml;
using System.Xml.Linq;

namespace PrinterApp.Devices.Hp;

/// <summary>Reads what an HP printer says of its cartridges, and what it offers to do with them (LEDM, ConsumableConfigDyn).</summary>
internal static class HpCartridgesPage
{
    public const string Path = "/DevMgmt/ConsumableConfigDyn.xml";

    private const string Cartridge = "ConsumableInfo", Label = "ConsumableLabelCode", State = "ConsumableState", LifeState = "ConsumableLifeState",
        Number = "ConsumableSelectibilityNumber", Subscription = "IsSubscription",
        Actions = "ConsumableStateAvailableActions", Supported = "SupportedActions", Action = "ConsumableStateAction";

    private static readonly Dictionary<char, string> Colors = new() { ['K'] = "#000000", ['C'] = "#00FFFF", ['M'] = "#FF00FF", ['Y'] = "#FFFF00" };

    /// <returns>In the form #RRGGBB.</returns>
    public static IReadOnlyList<string> ColorsOf(string label) => [.. label.Select(c => Colors[c])];

    /// <summary>A few letters of ink, and nothing that could change the form they are put in.</summary>
    public static bool IsLabel(string? label) => label is { Length: >= 1 and <= 4 } && label.All("CMYK".Contains) && label.Distinct().Count() == label.Length;

    /// <summary>The cartridges that are almost empty and with which the printer itself offers to go on.</summary>
    public static IReadOnlyList<string> Waiting(ReadOnlyMemory<byte> page) => Load(page) is not { } root ? [] :
        [.. Named(root, Cartridge).Where(IsWaiting).Select(LabelOf).OfType<string>().Where(IsLabel).Distinct()];

    /// <summary>How each cartridge is sold: its number in shops (62, 305XL...) when it gives one, or by a subscription.</summary>
    public static IReadOnlyList<(string Label, string? Number, bool IsSubscribed)> Sold(ReadOnlyMemory<byte> page) => Load(page) is not { } root ? [] :
        [.. from cartridge in Named(root, Cartridge)
            let label = LabelOf(cartridge)
            let number = Named(cartridge, Number).FirstOrDefault()?.Value.Trim()
            where IsLabel(label)
            select (label, IsNumber(number) ? number : null, cartridge.Descendants().Any(e => e.Name.LocalName == Subscription && e.Value.Trim() == "true"))];

    /// <summary>The page can be read, and speaks of this cartridge.</summary>
    public static bool Has(ReadOnlyMemory<byte> page, string label) => Load(page) is { } root && Named(root, Cartridge).Any(c => LabelOf(c) == label);

    /// <summary>The two pages differ at most by the state of this cartridge and by what can be done with it.</summary>
    public static bool IsSameApartFrom(string label, ReadOnlyMemory<byte> before, ReadOnlyMemory<byte> after) =>
        Load(before) is { } one && Load(after) is { } other && XNode.DeepEquals(Without(one, label), Without(other, label));

    private static bool IsNumber(string? number) =>
        number is { Length: >= 2 and <= 8 } && char.IsAsciiDigit(number[0]) && number.All(c => char.IsAsciiDigit(c) || char.IsAsciiLetterUpper(c)) && number.Any(c => c != '0');

    private static bool IsWaiting(XElement cartridge) => Named(cartridge, Actions).Any(actions =>
        Named(actions, State).Any(s => s.Value.Trim() == "veryLow")
        && Named(actions, Supported).SelectMany(s => Named(s, Action)).Any(a => a.Value.Trim() == "continue"));

    private static XElement Without(XElement root, string label)
    {
        foreach (var cartridge in Named(root, Cartridge).Where(c => LabelOf(c) == label))
        {
            Named(cartridge, Actions).ToList().ForEach(e => e.Remove());
            Named(cartridge, LifeState).SelectMany(s => Named(s, State)).ToList().ForEach(e => e.Remove());
        }
        return root;
    }

    private static string? LabelOf(XElement cartridge) => Named(cartridge, Label).FirstOrDefault()?.Value.Trim();

    private static IEnumerable<XElement> Named(XElement parent, string name) => parent.Elements().Where(e => e.Name.LocalName == name);

    private static XElement? Load(ReadOnlyMemory<byte> page)
    {
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(page.ToArray()), new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            return XDocument.Load(reader).Root;
        }
        catch (XmlException)
        {
            return null;
        }
    }
}
