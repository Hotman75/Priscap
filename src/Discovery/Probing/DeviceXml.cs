using System.Xml;
using System.Xml.Linq;

namespace PrinterApp.Discovery.Probing;

/// <summary>
/// Reads the XML of a device, which nobody can trust: no external file, no entity. Each maker writes its
/// own namespace version, so only the local names count.
/// </summary>
public static class DeviceXml
{
    private static readonly XmlReaderSettings Settings = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

    /// <returns>Null when this is not XML, or has another root.</returns>
    public static XElement? Load(ReadOnlyMemory<byte> xml, string rootName)
    {
        try
        {
            using var stream = new MemoryStream(xml.ToArray(), writable: false);
            using var reader = XmlReader.Create(stream, Settings);
            var root = XDocument.Load(reader).Root!;
            return root.Name.LocalName == rootName ? root : null;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    public static XElement? Child(this XElement element, string name) => element.Elements().FirstOrDefault(e => e.Name.LocalName == name);

    public static IEnumerable<XElement> Named(this XElement element, string name) => element.Descendants().Where(e => e.Name.LocalName == name);
}
