using System.Xml;
using System.Xml.Linq;

namespace PrinterApp.Discovery.Probing;

/// <summary>Who a scanner says it is, in its eSCL capabilities.</summary>
internal sealed record ScannerIdentity(string? Model, Guid? Uuid)
{
    /// <returns>Null when this is not the description of a scanner.</returns>
    public static ScannerIdentity? Read(ReadOnlyMemory<byte> xml)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        try
        {
            using var stream = new MemoryStream(xml.ToArray(), writable: false);
            using var reader = XmlReader.Create(stream, settings);
            var root = XDocument.Load(reader).Root!;
            if (root.Name.LocalName != "ScannerCapabilities") return null;
            // Each maker writes its own namespace version: only the local names count.
            string? Text(string name) => root.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim() is { Length: > 0 } text ? text : null;
            return new(Text("MakeAndModel"), DeviceUuid.Parse(Text("UUID")));
        }
        catch (XmlException)
        {
            return null;
        }
    }
}
