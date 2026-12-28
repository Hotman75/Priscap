using System.Xml;
using System.Xml.Linq;

namespace PrinterApp.Devices.Hp;

/// <summary>Reads what an HP printer shows on its own screen (LEDM, ProductStatusDyn).</summary>
internal static class HpAlertsPage
{
    /// <summary>The page comes from the network: more than any real printer says at once.</summary>
    private const int Most = 64;

    /// <summary>The names HP gives to the state of the printer and to its alerts, such as "scannerAdfMispick".</summary>
    public static IReadOnlyList<string> Read(ReadOnlyMemory<byte> page)
    {
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(page.ToArray()), new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            return [.. XDocument.Load(reader).Root!.Descendants()
                .Where(e => !e.HasElements && e.Name.LocalName is "StatusCategory" or "ProductStatusAlertID")
                .Take(Most).Select(e => e.Value.Trim()).Where(name => name.Length > 0).Distinct()];
        }
        catch (XmlException)
        {
            return [];
        }
    }
}
