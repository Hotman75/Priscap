using System.Globalization;
using System.IO.Compression;
using System.Xml;

namespace PrinterApp.Export.Texts;

/// <summary>A file for PowerPoint (Office Open XML, ISO/IEC 29500): a slide for each page, its texts where they stand on it.</summary>
internal static class SlidesFile
{
    private const string Main = "http://schemas.openxmlformats.org/presentationml/2006/main";
    private const string Drawing = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private const string Office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Package = "http://schemas.openxmlformats.org/package/2006/";

    /// <summary>What the format takes for the side of a slide, in points.</summary>
    private const double Shortest = 72, Longest = 4032;

    /// <summary>How high the letters of the font go, for a size of one: the first line stands that far under the top of its box.</summary>
    private const double Above = 0.905;

    /// <summary>Of the width of a text, left free after it: the letters of the font may be wider than those of the page.</summary>
    private const double Room = 0.06;

    public static void Write(IReadOnlyList<TextPage> pages, Stream output)
    {
        using var file = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        // All the slides of a file have one size: that of the first page.
        var slide = pages.Count == 0 ? (Width: 595.0, Height: 842.0) : (Width: Side(pages[0].Width), Height: Side(pages[0].Height));
        OfficeFile.AddXml(file, "[Content_Types].xml", x => WriteTypes(x, pages.Count));
        OfficeFile.AddXml(file, "_rels/.rels", x => WriteLinks(x, ("officeDocument", "ppt/presentation.xml")));
        OfficeFile.AddXml(file, "ppt/presentation.xml", x => WritePresentation(x, pages.Count, slide.Width, slide.Height));
        OfficeFile.AddXml(file, "ppt/_rels/presentation.xml.rels", x => WriteLinks(x,
            [("slideMaster", "slideMasters/slideMaster1.xml"), .. Enumerable.Range(1, pages.Count).Select(i => ("slide", $"slides/slide{i}.xml"))]));
        OfficeFile.AddXml(file, "ppt/theme/theme1.xml", SlidesTheme.Write);
        OfficeFile.AddXml(file, "ppt/slideMasters/slideMaster1.xml", WriteMaster);
        OfficeFile.AddXml(file, "ppt/slideMasters/_rels/slideMaster1.xml.rels", x => WriteLinks(x, ("slideLayout", "../slideLayouts/slideLayout1.xml"), ("theme", "../theme/theme1.xml")));
        OfficeFile.AddXml(file, "ppt/slideLayouts/slideLayout1.xml", WriteLayout);
        OfficeFile.AddXml(file, "ppt/slideLayouts/_rels/slideLayout1.xml.rels", x => WriteLinks(x, ("slideMaster", "../slideMasters/slideMaster1.xml")));
        for (var i = 0; i < pages.Count; i++)
        {
            var page = pages[i];
            OfficeFile.AddXml(file, $"ppt/slides/slide{i + 1}.xml", x => WriteSlide(x, page, slide.Width, slide.Height));
            OfficeFile.AddXml(file, $"ppt/slides/_rels/slide{i + 1}.xml.rels", x => WriteLinks(x, ("slideLayout", "../slideLayouts/slideLayout1.xml")));
        }

        static double Side(double points) => Math.Clamp(points, Shortest, Longest);
    }

    private static void WriteTypes(XmlWriter x, int slides)
    {
        const string Types = Package + "content-types";
        const string Show = "application/vnd.openxmlformats-officedocument.presentationml.";
        x.WriteStartElement("Types", Types);
        Add("Default", "Extension", "rels", "application/vnd.openxmlformats-package.relationships+xml");
        Add("Default", "Extension", "xml", "application/xml");
        Add("Override", "PartName", "/ppt/presentation.xml", Show + "presentation.main+xml");
        Add("Override", "PartName", "/ppt/slideMasters/slideMaster1.xml", Show + "slideMaster+xml");
        Add("Override", "PartName", "/ppt/slideLayouts/slideLayout1.xml", Show + "slideLayout+xml");
        Add("Override", "PartName", "/ppt/theme/theme1.xml", "application/vnd.openxmlformats-officedocument.theme+xml");
        for (var i = 1; i <= slides; i++) Add("Override", "PartName", $"/ppt/slides/slide{i}.xml", Show + "slide+xml");
        x.WriteEndElement();

        void Add(string kind, string key, string name, string type)
        {
            x.WriteStartElement(kind, Types);
            x.WriteAttributeString(key, name);
            x.WriteAttributeString("ContentType", type);
            x.WriteEndElement();
        }
    }

    /// <summary>Named r1, r2 and so on, in order.</summary>
    private static void WriteLinks(XmlWriter x, params IReadOnlyList<(string Kind, string Target)> links)
    {
        const string Links = Package + "relationships";
        x.WriteStartElement("Relationships", Links);
        for (var i = 0; i < links.Count; i++)
        {
            x.WriteStartElement("Relationship", Links);
            x.WriteAttributeString("Id", $"r{i + 1}");
            x.WriteAttributeString("Type", $"{Office}/{links[i].Kind}");
            x.WriteAttributeString("Target", links[i].Target);
            x.WriteEndElement();
        }
        x.WriteEndElement();
    }

    private static void WritePresentation(XmlWriter x, int slides, double width, double height)
    {
        StartRoot(x, "presentation");
        Start(x, "sldMasterIdLst");
        WriteId(x, "sldMasterId", 2147483648, 1);
        x.WriteEndElement();
        if (slides > 0)
        {
            Start(x, "sldIdLst");
            for (var i = 0; i < slides; i++) WriteId(x, "sldId", 256 + i, i + 2);
            x.WriteEndElement();
        }
        Empty(x, "sldSz", ("cx", Units(width)), ("cy", Units(height)));
        Empty(x, "notesSz", ("cx", Units(540)), ("cy", Units(720)));
        x.WriteEndElement();
    }

    private static void WriteId(XmlWriter x, string name, long id, int link)
    {
        Start(x, name);
        x.WriteAttributeString("id", id.ToString(CultureInfo.InvariantCulture));
        x.WriteAttributeString("r", "id", Office, $"r{link}");
        x.WriteEndElement();
    }

    private static void WriteMaster(XmlWriter x)
    {
        StartRoot(x, "sldMaster");
        Start(x, "cSld");
        Start(x, "bg");
        Start(x, "bgRef");
        x.WriteAttributeString("idx", "1001");
        EmptyDrawing(x, "schemeClr", ("val", "bg1"));
        x.WriteEndElement();
        x.WriteEndElement();
        StartShapes(x);
        x.WriteEndElement();
        x.WriteEndElement();
        Empty(x, "clrMap", ("bg1", "lt1"), ("tx1", "dk1"), ("bg2", "lt2"), ("tx2", "dk2"), ("accent1", "accent1"), ("accent2", "accent2"),
            ("accent3", "accent3"), ("accent4", "accent4"), ("accent5", "accent5"), ("accent6", "accent6"), ("hlink", "hlink"), ("folHlink", "folHlink"));
        Start(x, "sldLayoutIdLst");
        WriteId(x, "sldLayoutId", 2147483649, 1);
        x.WriteEndElement();
        x.WriteEndElement();
    }

    private static void WriteLayout(XmlWriter x)
    {
        StartRoot(x, "sldLayout");
        x.WriteAttributeString("type", "blank");
        Start(x, "cSld");
        StartShapes(x);
        x.WriteEndElement();
        x.WriteEndElement();
        x.WriteEndElement();
    }

    private static void WriteSlide(XmlWriter x, TextPage page, double width, double height)
    {
        // A page of another size is made to fit, in the middle.
        var scale = Math.Min(width / page.Width, height / page.Height);
        var (left, top) = ((width - page.Width * scale) / 2, (height - page.Height * scale) / 2);
        StartRoot(x, "sld");
        Start(x, "cSld");
        StartShapes(x);
        var id = 2;
        foreach (var box in page.Paragraphs.SelectMany(p => SlideBox.Of(p, page.Width, Above, Room))) WriteBox(x, box, id++, left, top, scale);
        x.WriteEndElement();
        x.WriteEndElement();
        x.WriteEndElement();
    }

    /// <summary>The format sets the order of all that follows.</summary>
    private static void WriteBox(XmlWriter x, SlideBox box, int id, double left, double top, double scale)
    {
        Start(x, "sp");
        Start(x, "nvSpPr");
        var number = id.ToString(CultureInfo.InvariantCulture);
        Empty(x, "cNvPr", ("id", number), ("name", $"Text {number}"));
        Empty(x, "cNvSpPr", ("txBox", "1"));
        Empty(x, "nvPr");
        x.WriteEndElement();

        Start(x, "spPr");
        StartDrawing(x, "xfrm");
        EmptyDrawing(x, "off", ("x", Units(left + box.Left * scale)), ("y", Units(top + box.Top * scale)));
        EmptyDrawing(x, "ext", ("cx", Units(box.Width * scale)), ("cy", Units(box.Height * scale)));
        x.WriteEndElement();
        StartDrawing(x, "prstGeom");
        x.WriteAttributeString("prst", "rect");
        EmptyDrawing(x, "avLst");
        x.WriteEndElement();
        EmptyDrawing(x, "noFill");
        x.WriteEndElement();

        Start(x, "txBody");
        // A single line never goes to a second one, whatever its letters.
        EmptyDrawing(x, "bodyPr", ("wrap", box.LineHeight is null ? "none" : "square"), ("lIns", "0"), ("tIns", "0"), ("rIns", "0"), ("bIns", "0"));
        EmptyDrawing(x, "lstStyle");
        StartDrawing(x, "p");
        StartDrawing(x, "pPr");
        // Which side the format counts from when text is read from the right is not sure: such lines all start at the same place.
        if (box.FirstIndent != 0 && box.LineHeight is not null && !box.IsRightToLeft)
        {
            x.WriteAttributeString("marL", Units(Math.Max(0, -box.FirstIndent) * scale));
            x.WriteAttributeString("indent", Units(box.FirstIndent * scale));
        }
        x.WriteAttributeString("algn", box.Align);
        if (box.IsRightToLeft) x.WriteAttributeString("rtl", "1");
        if (box.LineHeight is { } line)
        {
            StartDrawing(x, "lnSpc");
            EmptyDrawing(x, "spcPts", ("val", Hundredths(line * scale)));
            x.WriteEndElement();
        }
        x.WriteEndElement();
        StartDrawing(x, "r");
        StartDrawing(x, "rPr");
        x.WriteAttributeString("sz", Hundredths(box.Size * scale));
        if (box.IsBold) x.WriteAttributeString("b", "1");
        EmptyDrawing(x, "latin", ("typeface", OfficeFile.Font));
        EmptyDrawing(x, "cs", ("typeface", OfficeFile.Font));
        x.WriteEndElement();
        StartDrawing(x, "t");
        x.WriteString(OfficeFile.Clean(box.Text));
        // The text, its run, its paragraph, its body and the box.
        for (var i = 0; i < 5; i++) x.WriteEndElement();
    }

    /// <summary>The list of what stands on a slide, with the group that the format wants at its head.</summary>
    private static void StartShapes(XmlWriter x)
    {
        Start(x, "spTree");
        Start(x, "nvGrpSpPr");
        Empty(x, "cNvPr", ("id", "1"), ("name", ""));
        Empty(x, "cNvGrpSpPr");
        Empty(x, "nvPr");
        x.WriteEndElement();
        Empty(x, "grpSpPr");
    }

    private static void StartRoot(XmlWriter x, string name)
    {
        Start(x, name);
        x.WriteAttributeString("xmlns", "a", null, Drawing);
        x.WriteAttributeString("xmlns", "r", null, Office);
    }

    private static void Start(XmlWriter x, string name) => x.WriteStartElement("p", name, Main);

    private static void StartDrawing(XmlWriter x, string name) => x.WriteStartElement("a", name, Drawing);

    private static void Empty(XmlWriter x, string name, params ReadOnlySpan<(string Name, string Value)> attributes)
    {
        Start(x, name);
        foreach (var (key, value) in attributes) x.WriteAttributeString(key, value);
        x.WriteEndElement();
    }

    private static void EmptyDrawing(XmlWriter x, string name, params ReadOnlySpan<(string Name, string Value)> attributes)
    {
        StartDrawing(x, name);
        foreach (var (key, value) in attributes) x.WriteAttributeString(key, value);
        x.WriteEndElement();
    }

    /// <summary>The unit of the format for places: 12,700 in a point.</summary>
    private static string Units(double points) => ((long)Math.Round(points * 12700)).ToString(CultureInfo.InvariantCulture);

    /// <summary>The unit of the format for letters and lines, which it takes up to 1,584 points for the latter.</summary>
    private static string Hundredths(double points) => ((int)Math.Round(Math.Clamp(points, 1, 1584) * 100)).ToString(CultureInfo.InvariantCulture);
}
