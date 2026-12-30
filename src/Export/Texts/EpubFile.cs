using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace PrinterApp.Export.Texts;

/// <summary>A book for reading lights and phones (EPUB 3): one chapter, and a table of its headings.</summary>
internal static class EpubFile
{
    private const string Kind = "application/epub+zip", PageKind = "application/xhtml+xml";
    private const string Container = "urn:oasis:names:tc:opendocument:xmlns:container", Package = "http://www.idpf.org/2007/opf";
    private const string Dublin = "http://purl.org/dc/elements/1.1/", Epub = "http://www.idpf.org/2007/ops";
    private const string TextName = "text.xhtml", ContentsName = "nav.xhtml";

    public static void Write(IReadOnlyList<TextBlock> blocks, TextDetails details, Stream output)
    {
        var clean = details with { Title = OfficeFile.Clean(details.Title) };
        using var file = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        // First and not compressed: programs know the kind of the file from there.
        using (var kind = file.CreateEntry("mimetype", CompressionLevel.NoCompression).Open()) kind.Write(Encoding.ASCII.GetBytes(Kind));
        OfficeFile.AddXml(file, "META-INF/container.xml", WriteContainer);
        OfficeFile.AddXml(file, "book/package.opf", x => WritePackage(x, clean, blocks.Count(b => b.IsRightToLeft) * 2 > blocks.Count));
        OfficeFile.AddXml(file, "book/" + ContentsName, x => WritePage(x, clean, () => WriteContents(x, blocks, clean.Title)));
        OfficeFile.AddXml(file, "book/" + TextName, x => WritePage(x, clean, () => HtmlBody.Write(x, blocks)));
    }

    private static void WriteContainer(XmlWriter x)
    {
        x.WriteStartElement("container", Container);
        x.WriteAttributeString("version", "1.0");
        x.WriteStartElement("rootfiles", Container);
        x.WriteStartElement("rootfile", Container);
        x.WriteAttributeString("full-path", "book/package.opf");
        x.WriteAttributeString("media-type", "application/oebps-package+xml");
        x.WriteEndDocument();
    }

    private static void WritePackage(XmlWriter x, TextDetails details, bool isRightToLeft)
    {
        x.WriteStartElement("package", Package);
        x.WriteAttributeString("version", "3.0");
        x.WriteAttributeString("unique-identifier", "id");
        x.WriteStartElement("metadata", Package);
        x.WriteStartElement("dc", "identifier", Dublin);
        x.WriteAttributeString("id", "id");
        x.WriteString($"urn:uuid:{Guid.NewGuid()}");
        x.WriteEndElement();
        x.WriteElementString("dc", "title", Dublin, details.Title);
        x.WriteElementString("dc", "language", Dublin, details.Language);
        x.WriteStartElement("meta", Package);
        x.WriteAttributeString("property", "dcterms:modified");
        x.WriteString(DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
        x.WriteEndElement();
        x.WriteEndElement();
        x.WriteStartElement("manifest", Package);
        WriteItem(x, "text", TextName, null);
        WriteItem(x, "nav", ContentsName, "nav");
        x.WriteEndElement();
        x.WriteStartElement("spine", Package);
        // The side on which the pages are turned.
        if (isRightToLeft) x.WriteAttributeString("page-progression-direction", "rtl");
        x.WriteStartElement("itemref", Package);
        x.WriteAttributeString("idref", "text");
        x.WriteEndDocument();
    }

    private static void WriteItem(XmlWriter x, string id, string name, string? properties)
    {
        x.WriteStartElement("item", Package);
        x.WriteAttributeString("id", id);
        x.WriteAttributeString("href", name);
        x.WriteAttributeString("media-type", PageKind);
        if (properties is not null) x.WriteAttributeString("properties", properties);
        x.WriteEndElement();
    }

    private static void WritePage(XmlWriter x, TextDetails details, Action writeBody)
    {
        x.WriteStartElement("html", HtmlBody.Namespace);
        x.WriteAttributeString("lang", details.Language);
        x.WriteAttributeString("xml", "lang", null, details.Language);
        x.WriteStartElement("head", HtmlBody.Namespace);
        x.WriteElementString("title", HtmlBody.Namespace, details.Title);
        x.WriteElementString("style", HtmlBody.Namespace, HtmlBody.Style);
        x.WriteEndElement();
        writeBody();
        x.WriteEndElement();
    }

    /// <summary>A book has to have one entry at least: its title, when the text has no heading.</summary>
    private static void WriteContents(XmlWriter x, IReadOnlyList<TextBlock> blocks, string title)
    {
        x.WriteStartElement("body", HtmlBody.Namespace);
        x.WriteStartElement("nav", HtmlBody.Namespace);
        x.WriteAttributeString("epub", "type", Epub, "toc");
        x.WriteStartElement("ol", HtmlBody.Namespace);
        var hasHeading = false;
        for (var i = 0; i < blocks.Count; i++)
        {
            if (blocks[i] is not TextHeading heading) continue;
            hasHeading = true;
            WriteEntry(x, $"{TextName}#{HtmlBody.HeadingId(i)}", OfficeFile.Clean(heading.Text), heading.IsRightToLeft);
        }
        if (!hasHeading) WriteEntry(x, TextName, title, isRightToLeft: false);
        x.WriteEndElement();
        x.WriteEndElement();
        x.WriteEndElement();
    }

    private static void WriteEntry(XmlWriter x, string target, string text, bool isRightToLeft)
    {
        x.WriteStartElement("li", HtmlBody.Namespace);
        if (isRightToLeft) x.WriteAttributeString("dir", "rtl");
        x.WriteStartElement("a", HtmlBody.Namespace);
        x.WriteAttributeString("href", target);
        x.WriteString(text);
        x.WriteEndElement();
        x.WriteEndElement();
    }
}
