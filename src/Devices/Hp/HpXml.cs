using System.Xml;
using System.Xml.Linq;

namespace PrinterApp.Devices.Hp;

/// <summary>Opens a page of an HP printer: what comes from the network reaches nothing else.</summary>
internal static class HpXml
{
    private const int MostNames = 10;

    /// <returns>Null when it is not XML.</returns>
    public static XElement? Load(ReadOnlyMemory<byte> page)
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

    /// <summary>For the journal: the names alone, as the values may be private.</summary>
    /// <returns>The elements whose own text is not the same in both pages; the first ones only.</returns>
    public static IReadOnlyList<string> DifferentNames(ReadOnlyMemory<byte> before, ReadOnlyMemory<byte> after)
    {
        var (one, other) = (Leaves(before), Leaves(after));
        return [.. one.Except(other).Concat(other.Except(one)).Select(leaf => leaf.Name).Distinct().Take(MostNames)];
    }

    private static List<(string Name, string Text)> Leaves(ReadOnlyMemory<byte> page) =>
        Load(page) is { } root ? [.. root.Descendants().Where(e => !e.HasElements).Select(e => (e.Name.LocalName, e.Value.Trim()))] : [];
}
