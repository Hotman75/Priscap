using System.Xml;

namespace PrinterApp.Export.Texts;

/// <summary>The colors and fonts that a file for PowerPoint cannot do without. The slides use none but black on white.</summary>
internal static class SlidesTheme
{
    private const string Drawing = "http://schemas.openxmlformats.org/drawingml/2006/main";

    private static readonly (string Name, string Color)[] Colors =
    [
        ("dk1", "000000"), ("lt1", "FFFFFF"), ("dk2", "44546A"), ("lt2", "E7E6E6"), ("accent1", "4472C4"), ("accent2", "ED7D31"),
        ("accent3", "A5A5A5"), ("accent4", "FFC000"), ("accent5", "5B9BD5"), ("accent6", "70AD47"), ("hlink", "0563C1"), ("folHlink", "954F72"),
    ];

    public static void Write(XmlWriter x)
    {
        Start(x, "theme", "name", "Pages");
        Start(x, "themeElements");
        Start(x, "clrScheme", "name", "Pages");
        foreach (var (name, color) in Colors)
        {
            Start(x, name);
            Empty(x, "srgbClr", "val", color);
            x.WriteEndElement();
        }
        x.WriteEndElement();
        Start(x, "fontScheme", "name", "Pages");
        foreach (var fonts in (string[])["majorFont", "minorFont"])
        {
            Start(x, fonts);
            Empty(x, "latin", "typeface", OfficeFile.Font);
            Empty(x, "ea", "typeface", "");
            Empty(x, "cs", "typeface", "");
            x.WriteEndElement();
        }
        x.WriteEndElement();
        Start(x, "fmtScheme", "name", "Pages");
        // Three of each is the least the format takes.
        WriteThree(x, "fillStyleLst", WriteFill);
        WriteThree(x, "lnStyleLst", w =>
        {
            Start(w, "ln", "w", "6350");
            WriteFill(w);
            w.WriteEndElement();
        });
        WriteThree(x, "effectStyleLst", w =>
        {
            Start(w, "effectStyle");
            Start(w, "effectLst");
            w.WriteEndElement();
            w.WriteEndElement();
        });
        WriteThree(x, "bgFillStyleLst", WriteFill);
        x.WriteEndElement();
        x.WriteEndElement();
        x.WriteEndElement();
    }

    private static void WriteThree(XmlWriter x, string name, Action<XmlWriter> write)
    {
        Start(x, name);
        for (var i = 0; i < 3; i++) write(x);
        x.WriteEndElement();
    }

    private static void WriteFill(XmlWriter x)
    {
        Start(x, "solidFill");
        Empty(x, "schemeClr", "val", "phClr");
        x.WriteEndElement();
    }

    private static void Start(XmlWriter x, string name, string? key = null, string? value = null)
    {
        x.WriteStartElement("a", name, Drawing);
        if (key is not null) x.WriteAttributeString(key, value);
    }

    private static void Empty(XmlWriter x, string name, string key, string value)
    {
        Start(x, name, key, value);
        x.WriteEndElement();
    }
}
