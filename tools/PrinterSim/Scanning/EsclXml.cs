using System.Xml;
using System.Xml.Linq;

namespace PrinterApp.PrinterSim.Scanning;

/// <summary>Reads the XML of eSCL by local names: devices and clients do not agree on the namespaces.</summary>
internal static class EsclXml
{
    private const int MaximumLength = 64 * 1024;

    // No document type: its entities could grow without limit or read files.
    private static readonly XmlReaderSettings Safe = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

    public static XElement Parse(ReadOnlyMemory<byte> data)
    {
        if (data.Length > MaximumLength) throw new InvalidXmlException("The XML is too long.");
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(data.ToArray()), Safe);
            return XElement.Load(reader);
        }
        catch (XmlException ex)
        {
            throw new InvalidXmlException(ex.Message);
        }
    }

    public static IEnumerable<XElement> All(this XElement element, string name) => element.Descendants().Where(e => e.Name.LocalName == name);

    /// <summary>The text of a direct child, or null.</summary>
    public static string? Text(this XElement element, string name) =>
        element.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim();
}
