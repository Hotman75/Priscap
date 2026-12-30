using System.Text;
using System.Xml;

namespace PrinterApp.Export.Texts;

/// <summary>A web page in one file, that needs nothing from elsewhere.</summary>
internal static class HtmlFile
{
    public static void Write(IReadOnlyList<TextBlock> blocks, TextDetails details, Stream output)
    {
        using var x = XmlWriter.Create(output, new() { Encoding = new UTF8Encoding(false), OmitXmlDeclaration = true, CloseOutput = false });
        x.WriteDocType("html", null, null, null);
        x.WriteStartElement("html", HtmlBody.Namespace);
        x.WriteAttributeString("lang", details.Language);
        x.WriteStartElement("head", HtmlBody.Namespace);
        WriteMeta(x, ("charset", "utf-8"));
        WriteMeta(x, ("name", "viewport"), ("content", "width=device-width, initial-scale=1"));
        x.WriteElementString("title", HtmlBody.Namespace, OfficeFile.Clean(details.Title));
        x.WriteElementString("style", HtmlBody.Namespace, "body{max-width:45em;margin:2em auto;padding:0 1em;font-family:sans-serif;line-height:1.5}" + HtmlBody.Style);
        x.WriteEndElement();
        HtmlBody.Write(x, blocks);
        x.WriteEndElement();
    }

    private static void WriteMeta(XmlWriter x, params ReadOnlySpan<(string Name, string Value)> attributes)
    {
        x.WriteStartElement("meta", HtmlBody.Namespace);
        foreach (var (name, value) in attributes) x.WriteAttributeString(name, value);
        x.WriteEndElement();
    }
}
