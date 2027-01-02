using System.Xml;
using System.Xml.Linq;

namespace PrinterApp.Devices.Hp;

/// <summary>Opens a page of an HP printer: what comes from the network reaches nothing else.</summary>
internal static class HpXml
{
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
}
