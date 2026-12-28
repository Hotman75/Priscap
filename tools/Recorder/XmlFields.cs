using System.Text;
using System.Xml;
using PrinterApp.Recorder.Privacy;

namespace PrinterApp.Recorder;

/// <summary>Every value of an XML page, as a program would understand it: entities, CDATA and attributes included.</summary>
internal static class XmlFields
{
    /// <exception cref="XmlException">The page is damaged, or is not XML.</exception>
    public static IReadOnlyList<Field> Read(byte[] page)
    {
        var fields = new List<Field>();
        var open = new Stack<StringBuilder>();
        using var reader = Open(new XmlTextReader(new MemoryStream(page, writable: false)));
        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                    var (name, isEmpty) = (LocalName(reader.Name), reader.IsEmptyElement);
                    while (reader.MoveToNextAttribute())
                        if (reader.Name != "xmlns" && !reader.Name.StartsWith("xmlns:", StringComparison.Ordinal))
                            Add(LocalName(reader.Name), reader.Value, FieldOrigin.XmlAttribute);
                    if (!isEmpty) open.Push(new());
                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace:
                    open.Peek().Append(reader.Value);
                    break;
                case XmlNodeType.EndElement:
                    Add(LocalName(reader.Name), open.Pop().ToString(), FieldOrigin.XmlElement);
                    break;
                case XmlNodeType.Comment or XmlNodeType.ProcessingInstruction:
                    Add("comment", reader.Value, FieldOrigin.XmlComment);
                    break;
            }
        }
        return fields;

        void Add(string name, string value, FieldOrigin origin)
        {
            if (value.Trim() is { Length: > 0 } content) fields.Add(new(name, ByteText.FromReadable(content), origin));
        }
    }

    /// <summary>Nothing outside of the page is ever read. Prefixes may be undeclared: some printers forget them.</summary>
    public static XmlTextReader Open(XmlTextReader reader)
    {
        reader.Namespaces = false;
        reader.DtdProcessing = DtdProcessing.Prohibit;
        reader.XmlResolver = null;
        reader.EntityHandling = EntityHandling.ExpandEntities; // an unknown one is an error
        return reader;
    }

    public static string LocalName(string name) => name[(name.IndexOf(':', StringComparison.Ordinal) + 1)..];
}
