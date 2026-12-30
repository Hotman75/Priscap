using System.Globalization;
using System.IO.Compression;
using System.Xml;

namespace PrinterApp.Export.Texts;

/// <summary>A file for Word (Office Open XML, ISO/IEC 29500).</summary>
internal static class WordFile
{
    private const string Main = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private const string Office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Package = "http://schemas.openxmlformats.org/package/2006/";

    public static void Write(IReadOnlyList<TextPage> pages, Stream output)
    {
        using var file = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        OfficeFile.AddXml(file, "[Content_Types].xml", WriteTypes);
        OfficeFile.AddXml(file, "_rels/.rels", x => WriteLink(x, "word/document.xml", "officeDocument"));
        OfficeFile.AddXml(file, "word/_rels/document.xml.rels", x => WriteLink(x, "styles.xml", "styles"));
        OfficeFile.AddXml(file, "word/styles.xml", WriteStyles);
        OfficeFile.AddXml(file, "word/document.xml", x => WriteDocument(x, pages));
    }

    private static void WriteTypes(XmlWriter x)
    {
        const string Types = Package + "content-types";
        const string Word = "application/vnd.openxmlformats-officedocument.wordprocessingml.";
        x.WriteStartElement("Types", Types);
        foreach (var (kind, key, name, type) in new[]
        {
            ("Default", "Extension", "rels", "application/vnd.openxmlformats-package.relationships+xml"),
            ("Default", "Extension", "xml", "application/xml"),
            ("Override", "PartName", "/word/document.xml", Word + "document.main+xml"),
            ("Override", "PartName", "/word/styles.xml", Word + "styles+xml"),
        })
        {
            x.WriteStartElement(kind, Types);
            x.WriteAttributeString(key, name);
            x.WriteAttributeString("ContentType", type);
            x.WriteEndElement();
        }
        x.WriteEndElement();
    }

    private static void WriteLink(XmlWriter x, string target, string kind)
    {
        const string Links = Package + "relationships";
        x.WriteStartElement("Relationships", Links);
        x.WriteStartElement("Relationship", Links);
        x.WriteAttributeString("Id", "r1");
        x.WriteAttributeString("Type", $"{Office}/{kind}");
        x.WriteAttributeString("Target", target);
        x.WriteEndElement();
        x.WriteEndElement();
    }

    private static void WriteStyles(XmlWriter x)
    {
        Start(x, "styles");
        Start(x, "docDefaults");
        Start(x, "rPrDefault");
        Start(x, "rPr");
        Empty(x, "rFonts", ("ascii", OfficeFile.Font), ("hAnsi", OfficeFile.Font), ("cs", OfficeFile.Font));
        // The letters, their two groups, the defaults and the root.
        for (var i = 0; i < 4; i++) x.WriteEndElement();
    }

    private static void WriteDocument(XmlWriter x, IReadOnlyList<TextPage> pages)
    {
        Start(x, "document");
        Start(x, "body");
        for (var i = 0; i < pages.Count; i++)
        {
            var (page, isLast) = (pages[i], i == pages.Count - 1);
            for (var j = 0; j < page.Paragraphs.Count; j++) WriteParagraph(x, page.Paragraphs[j], page, !isLast && j == page.Paragraphs.Count - 1);
            if (page.Paragraphs.Count == 0)
            {
                // The size of a page goes with its last paragraph.
                Start(x, "p");
                if (!isLast)
                {
                    Start(x, "pPr");
                    WritePage(x, page);
                    x.WriteEndElement();
                }
                x.WriteEndElement();
            }
            if (isLast) WritePage(x, page);
        }
        x.WriteEndElement();
        x.WriteEndElement();
    }

    /// <summary>The format sets the order of all that follows.</summary>
    private static void WriteParagraph(XmlWriter x, TextParagraph paragraph, TextPage page, bool isLastOfPage)
    {
        Start(x, "p");
        Start(x, "pPr");
        if (paragraph.Parts.Count > 1)
        {
            Start(x, "tabs");
            foreach (var part in paragraph.Parts.Skip(1)) Empty(x, "tab", ("val", "left"), ("pos", Twips(part.At - page.Lead)));
            x.WriteEndElement();
        }
        if (paragraph.IsRightToLeft) Empty(x, "bidi");
        Empty(x, "spacing", ("before", Twips(paragraph.Before)), ("after", "0"), ("line", Twips(paragraph.LineHeight)), ("lineRule", "atLeast"));
        var first = paragraph.FirstIndent;
        if (paragraph.Indent != 0 || first != 0 || paragraph.EndIndent != 0)
            Empty(x, "ind", ("left", Twips(paragraph.Indent)), ("right", Twips(paragraph.EndIndent)), (first < 0 ? "hanging" : "firstLine", Twips(Math.Abs(first))));
        if (paragraph.Side != TextSide.Start) Empty(x, "jc", ("val", paragraph.Side == TextSide.Center ? "center" : "right"));
        if (isLastOfPage) WritePage(x, page);
        x.WriteEndElement();

        for (var i = 0; i < paragraph.Parts.Count; i++)
        {
            var isBold = paragraph.Parts[i].IsBold;
            if (i == 0 || isBold != paragraph.Parts[i - 1].IsBold)
            {
                if (i > 0) x.WriteEndElement();
                Start(x, "r");
                WriteLetters(x, paragraph, isBold);
            }
            if (i > 0) Empty(x, "tab");
            Start(x, "t");
            x.WriteAttributeString("xml", "space", null, "preserve");
            x.WriteString(OfficeFile.Clean(paragraph.Parts[i].Text));
            x.WriteEndElement();
        }
        if (paragraph.Parts.Count > 0) x.WriteEndElement();
        x.WriteEndElement();
    }

    private static void WriteLetters(XmlWriter x, TextParagraph paragraph, bool isBold)
    {
        Start(x, "rPr");
        if (isBold)
        {
            Empty(x, "b");
            Empty(x, "bCs");
        }
        var size = ((int)Math.Round(paragraph.Size * 2)).ToString(CultureInfo.InvariantCulture);
        Empty(x, "sz", ("val", size));
        Empty(x, "szCs", ("val", size));
        if (paragraph.IsRightToLeft) Empty(x, "rtl");
        x.WriteEndElement();
    }

    private static void WritePage(XmlWriter x, TextPage page)
    {
        var (left, right) = page.IsRightToLeft ? (page.Trail, page.Lead) : (page.Lead, page.Trail);
        Start(x, "sectPr");
        Empty(x, "pgSz", ("w", Twips(page.Width)), ("h", Twips(page.Height)), ("orient", page.Width > page.Height ? "landscape" : "portrait"));
        Empty(x, "pgMar", ("top", Twips(page.Top)), ("right", Twips(right)), ("bottom", Twips(page.Bottom)), ("left", Twips(left)), ("header", "0"), ("footer", "0"), ("gutter", "0"));
        x.WriteEndElement();
    }

    private static void Start(XmlWriter x, string name) => x.WriteStartElement("w", name, Main);

    private static void Empty(XmlWriter x, string name, params ReadOnlySpan<(string Name, string Value)> attributes)
    {
        Start(x, name);
        foreach (var (key, value) in attributes) x.WriteAttributeString("w", key, Main, value);
        x.WriteEndElement();
    }

    /// <summary>The unit of the format: a twentieth of a point.</summary>
    private static string Twips(double points) => ((int)Math.Round(points * 20)).ToString(CultureInfo.InvariantCulture);
}
