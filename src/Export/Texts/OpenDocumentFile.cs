using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace PrinterApp.Export.Texts;

/// <summary>A text for LibreOffice (OpenDocument 1.3, ISO/IEC 26300).</summary>
internal static class OpenDocumentFile
{
    private const string Kind = "application/vnd.oasis.opendocument.text";
    private const string Bold = "Bold";
    private const string Names = "urn:oasis:names:tc:opendocument:xmlns:";
    private const string Office = Names + "office:1.0", Style = Names + "style:1.0", Text = Names + "text:1.0";
    private const string Look = Names + "xsl-fo-compatible:1.0", Manifest = Names + "manifest:1.0";

    public static void Write(IReadOnlyList<TextPage> pages, Stream output)
    {
        using var file = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        // First and not compressed: programs know the kind of the file from there.
        using (var kind = file.CreateEntry("mimetype", CompressionLevel.NoCompression).Open()) kind.Write(Encoding.ASCII.GetBytes(Kind));
        OfficeFile.AddXml(file, "META-INF/manifest.xml", WriteManifest);
        OfficeFile.AddXml(file, "styles.xml", x => WriteStyles(x, pages));
        OfficeFile.AddXml(file, "content.xml", x => WriteContent(x, pages));
    }

    private static void WriteManifest(XmlWriter x)
    {
        x.WriteStartElement("manifest", "manifest", Manifest);
        x.WriteAttributeString("version", Manifest, "1.3");
        foreach (var (path, type) in new[] { ("/", Kind), ("content.xml", "text/xml"), ("styles.xml", "text/xml") })
        {
            x.WriteStartElement("file-entry", Manifest);
            x.WriteAttributeString("full-path", Manifest, path);
            x.WriteAttributeString("media-type", Manifest, type);
            x.WriteEndElement();
        }
        x.WriteEndElement();
    }

    /// <summary>Each page has its own size and margins.</summary>
    private static void WriteStyles(XmlWriter x, IReadOnlyList<TextPage> pages)
    {
        StartRoot(x, "document-styles");
        x.WriteStartElement("styles", Office);
        x.WriteStartElement("default-style", Style);
        x.WriteAttributeString("family", Style, "paragraph");
        x.WriteStartElement("text-properties", Style);
        x.WriteAttributeString("font-family", Look, OfficeFile.Font);
        x.WriteAttributeString("font-family-asian", Style, OfficeFile.Font);
        x.WriteAttributeString("font-family-complex", Style, OfficeFile.Font);
        for (var i = 0; i < 3; i++) x.WriteEndElement();

        x.WriteStartElement("automatic-styles", Office);
        for (var i = 0; i < pages.Count; i++)
        {
            var page = pages[i];
            var (left, right) = page.IsRightToLeft ? (page.Trail, page.Lead) : (page.Lead, page.Trail);
            x.WriteStartElement("page-layout", Style);
            x.WriteAttributeString("name", Style, $"L{i}");
            x.WriteStartElement("page-layout-properties", Style);
            foreach (var (name, value) in new[]
            {
                ("page-width", page.Width), ("page-height", page.Height), ("margin-top", page.Top),
                ("margin-bottom", page.Bottom), ("margin-left", left), ("margin-right", right),
            })
                x.WriteAttributeString(name, Look, Points(value));
            x.WriteAttributeString("print-orientation", Style, page.Width > page.Height ? "landscape" : "portrait");
            x.WriteEndElement();
            x.WriteEndElement();
        }
        x.WriteEndElement();

        x.WriteStartElement("master-styles", Office);
        for (var i = 0; i < pages.Count; i++)
        {
            x.WriteStartElement("master-page", Style);
            x.WriteAttributeString("name", Style, $"M{i}");
            x.WriteAttributeString("page-layout-name", Style, $"L{i}");
            x.WriteEndElement();
        }
        x.WriteEndElement();
        x.WriteEndElement();
    }

    private static void WriteContent(XmlWriter x, IReadOnlyList<TextPage> pages)
    {
        StartRoot(x, "document-content");
        x.WriteStartElement("automatic-styles", Office);
        if (pages.Any(p => p.Paragraphs.Any(t => t.Parts.Any(part => part.IsBold)))) WriteBoldStyle(x);
        for (var i = 0; i < pages.Count; i++)
        {
            for (var j = 0; j < pages[i].Paragraphs.Count; j++) WriteStyle(x, StyleName(i, j), j == 0 ? i : null, pages[i].Paragraphs[j], pages[i]);
            if (pages[i].Paragraphs.Count == 0) WriteStyle(x, StyleName(i, 0), i, null, pages[i]);
        }
        x.WriteEndElement();

        x.WriteStartElement("body", Office);
        x.WriteStartElement("text", Office);
        for (var i = 0; i < pages.Count; i++)
        {
            for (var j = 0; j < Math.Max(1, pages[i].Paragraphs.Count); j++)
            {
                x.WriteStartElement("p", Text);
                x.WriteAttributeString("style-name", Text, StyleName(i, j));
                var parts = j < pages[i].Paragraphs.Count ? pages[i].Paragraphs[j].Parts : [];
                for (var k = 0; k < parts.Count; k++)
                {
                    if (k > 0)
                    {
                        x.WriteStartElement("tab", Text);
                        x.WriteEndElement();
                    }
                    if (parts[k].IsBold)
                    {
                        x.WriteStartElement("span", Text);
                        x.WriteAttributeString("style-name", Text, Bold);
                    }
                    x.WriteString(OfficeFile.Clean(parts[k].Text));
                    if (parts[k].IsBold) x.WriteEndElement();
                }
                x.WriteEndElement();
            }
        }
        x.WriteEndElement();
        x.WriteEndElement();
        x.WriteEndElement();
    }

    private static void WriteBoldStyle(XmlWriter x)
    {
        x.WriteStartElement("style", Style);
        x.WriteAttributeString("name", Style, Bold);
        x.WriteAttributeString("family", Style, "text");
        x.WriteStartElement("text-properties", Style);
        x.WriteAttributeString("font-weight", Look, "bold");
        x.WriteAttributeString("font-weight-asian", Style, "bold");
        x.WriteAttributeString("font-weight-complex", Style, "bold");
        x.WriteEndElement();
        x.WriteEndElement();
    }

    /// <param name="page">The one that starts with this paragraph.</param>
    private static void WriteStyle(XmlWriter x, string name, int? page, TextParagraph? paragraph, TextPage around)
    {
        x.WriteStartElement("style", Style);
        x.WriteAttributeString("name", Style, name);
        x.WriteAttributeString("family", Style, "paragraph");
        if (page is { } number) x.WriteAttributeString("master-page-name", Style, $"M{number}");
        if (paragraph is not null)
        {
            x.WriteStartElement("paragraph-properties", Style);
            x.WriteAttributeString("margin-top", Look, Points(paragraph.Before));
            x.WriteAttributeString("margin-bottom", Look, "0pt");
            x.WriteAttributeString("line-height-at-least", Style, Points(paragraph.LineHeight));
            // LibreOffice counts "left" from where the text starts, even for text read from the right.
            x.WriteAttributeString("margin-left", Look, Points(paragraph.Indent));
            x.WriteAttributeString("margin-right", Look, Points(paragraph.EndIndent));
            x.WriteAttributeString("text-indent", Look, Points(paragraph.FirstIndent));
            x.WriteAttributeString("text-align", Look, paragraph.Side switch { TextSide.Center => "center", TextSide.End => "end", _ => "start" });
            if (paragraph.IsRightToLeft) x.WriteAttributeString("writing-mode", Style, "rl-tb");
            if (paragraph.Parts.Count > 1)
            {
                x.WriteStartElement("tab-stops", Style);
                foreach (var part in paragraph.Parts.Skip(1))
                {
                    x.WriteStartElement("tab-stop", Style);
                    // From the indent of the paragraph, not from the margin.
                    x.WriteAttributeString("position", Style, Points(part.At - around.Lead - paragraph.Indent));
                    x.WriteEndElement();
                }
                x.WriteEndElement();
            }
            x.WriteEndElement();
            x.WriteStartElement("text-properties", Style);
            x.WriteAttributeString("font-size", Look, Points(paragraph.Size));
            x.WriteAttributeString("font-size-asian", Style, Points(paragraph.Size));
            x.WriteAttributeString("font-size-complex", Style, Points(paragraph.Size));
            x.WriteEndElement();
        }
        x.WriteEndElement();
    }

    private static void StartRoot(XmlWriter x, string name)
    {
        x.WriteStartElement("office", name, Office);
        x.WriteAttributeString("xmlns", "style", null, Style);
        x.WriteAttributeString("xmlns", "text", null, Text);
        x.WriteAttributeString("xmlns", "fo", null, Look);
        x.WriteAttributeString("version", Office, "1.3");
    }

    private static string StyleName(int page, int paragraph) => string.Create(CultureInfo.InvariantCulture, $"P{page}_{paragraph}");

    private static string Points(double value) => OfficeFile.Number(value) + "pt";
}
