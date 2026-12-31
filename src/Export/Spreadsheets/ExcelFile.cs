using System.Globalization;
using System.IO.Compression;
using System.Xml;
using PrinterApp.Export.Texts;

namespace PrinterApp.Export.Spreadsheets;

/// <summary>A spreadsheet for Excel (SpreadsheetML, ISO/IEC 29500), with a sheet for each page.</summary>
internal static class ExcelFile
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Links = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Kind = "application/vnd.openxmlformats-officedocument.spreadsheetml.";

    /// <summary>The numbers below are those of the formats that come with the program.</summary>
    private const int FirstFormat = 164;

    public static void Write(IReadOnlyList<ReadPage> pages, Stream output)
    {
        var styles = CellStyle.In(pages);
        using var file = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        OfficeFile.AddXml(file, "[Content_Types].xml", x => WriteKinds(x, pages.Count));
        OfficeFile.AddXml(file, "_rels/.rels", x => WriteLinks(x, [("officeDocument", "xl/workbook.xml")]));
        OfficeFile.AddXml(file, "xl/workbook.xml", x => WriteBook(x, pages.Count));
        OfficeFile.AddXml(file, "xl/_rels/workbook.xml.rels", x => WriteLinks(x, [.. Enumerable.Range(1, pages.Count).Select(i => ("worksheet", $"worksheets/sheet{i}.xml")), ("styles", "styles.xml")]));
        OfficeFile.AddXml(file, "xl/styles.xml", x => WriteStyles(x, styles));
        for (var i = 0; i < pages.Count; i++)
        {
            var page = pages[i];
            OfficeFile.AddXml(file, $"xl/worksheets/sheet{i + 1}.xml", x => WriteSheet(x, page, styles));
        }
    }

    private static void WriteKinds(XmlWriter x, int sheets)
    {
        x.WriteStartElement("Types", "http://schemas.openxmlformats.org/package/2006/content-types");
        Element(x, "Default", ("Extension", "rels"), ("ContentType", "application/vnd.openxmlformats-package.relationships+xml"));
        Element(x, "Default", ("Extension", "xml"), ("ContentType", "application/xml"));
        Element(x, "Override", ("PartName", "/xl/workbook.xml"), ("ContentType", Kind + "sheet.main+xml"));
        Element(x, "Override", ("PartName", "/xl/styles.xml"), ("ContentType", Kind + "styles+xml"));
        for (var i = 1; i <= sheets; i++) Element(x, "Override", ("PartName", $"/xl/worksheets/sheet{i}.xml"), ("ContentType", Kind + "worksheet+xml"));
        x.WriteEndElement();
    }

    private static void WriteLinks(XmlWriter x, IReadOnlyList<(string Kind, string Target)> links)
    {
        x.WriteStartElement("Relationships", "http://schemas.openxmlformats.org/package/2006/relationships");
        for (var i = 0; i < links.Count; i++) Element(x, "Relationship", ("Id", $"r{i + 1}"), ("Type", $"{Links}/{links[i].Kind}"), ("Target", links[i].Target));
        x.WriteEndElement();
    }

    private static void WriteBook(XmlWriter x, int sheets)
    {
        x.WriteStartElement("workbook", Main);
        x.WriteAttributeString("xmlns", "r", null, Links);
        x.WriteStartElement("bookViews", Main);
        x.WriteElementString("workbookView", Main, "");
        x.WriteEndElement();
        x.WriteStartElement("sheets", Main);
        for (var i = 1; i <= sheets; i++)
        {
            x.WriteStartElement("sheet", Main);
            x.WriteAttributeString("name", $"Page {i}");
            x.WriteAttributeString("sheetId", Number(i));
            x.WriteAttributeString("id", Links, $"r{i}");
            x.WriteEndElement();
        }
        x.WriteEndElement();
        x.WriteEndElement();
    }

    private static void WriteStyles(XmlWriter x, CellStyle[] styles)
    {
        var formats = styles.Select(s => s.Number).OfType<NumberLook>().Select(FormatOf).Distinct().ToArray();
        x.WriteStartElement("styleSheet", Main);
        if (formats.Length > 0)
        {
            Start(x, "numFmts", formats.Length);
            for (var i = 0; i < formats.Length; i++) Element(x, "numFmt", ("numFmtId", Number(FirstFormat + i)), ("formatCode", formats[i]));
            x.WriteEndElement();
        }

        Start(x, "fonts", 2);
        foreach (var isBold in new[] { false, true })
        {
            x.WriteStartElement("font", Main);
            if (isBold) Element(x, "b");
            Element(x, "sz", ("val", "11"));
            Element(x, "name", ("val", OfficeFile.Font));
            x.WriteEndElement();
        }
        x.WriteEndElement();

        // The program keeps the first two for itself.
        Start(x, "fills", 3);
        foreach (var pattern in new[] { "none", "gray125", "solid" })
        {
            x.WriteStartElement("fill", Main);
            x.WriteStartElement("patternFill", Main);
            x.WriteAttributeString("patternType", pattern);
            if (pattern == "solid") Element(x, "fgColor", ("rgb", $"FF{ReadCell.DoubtColor}"));
            x.WriteEndElement();
            x.WriteEndElement();
        }
        x.WriteEndElement();

        Start(x, "borders", 2);
        foreach (var isDrawn in new[] { false, true })
        {
            x.WriteStartElement("border", Main);
            foreach (var side in new[] { "left", "right", "top", "bottom" })
            {
                x.WriteStartElement(side, Main);
                if (isDrawn)
                {
                    x.WriteAttributeString("style", "thin");
                    Element(x, "color", ("rgb", "FFBFBFBF"));
                }
                x.WriteEndElement();
            }
            x.WriteEndElement();
        }
        x.WriteEndElement();

        Start(x, "cellStyleXfs", 1);
        Element(x, "xf", ("numFmtId", "0"), ("fontId", "0"), ("fillId", "0"), ("borderId", "0"));
        x.WriteEndElement();

        // The first one is that of the empty cells.
        Start(x, "cellXfs", styles.Length + 1);
        Element(x, "xf", ("numFmtId", "0"), ("fontId", "0"), ("fillId", "0"), ("borderId", "0"), ("xfId", "0"));
        foreach (var style in styles)
        {
            x.WriteStartElement("xf", Main);
            // Not the format of a text for the others: an amount typed over a wrong one would not count.
            x.WriteAttributeString("numFmtId", Number(style.Number is { } look ? FirstFormat + Array.IndexOf(formats, FormatOf(look)) : 0));
            x.WriteAttributeString("fontId", style.IsBold ? "1" : "0");
            x.WriteAttributeString("fillId", style.IsDoubtful ? "2" : "0");
            x.WriteAttributeString("borderId", style.IsInTable ? "1" : "0");
            x.WriteAttributeString("xfId", "0");
            foreach (var part in new[] { "NumberFormat", "Font", "Fill", "Border", "Alignment" }) x.WriteAttributeString($"apply{part}", "1");
            x.WriteStartElement("alignment", Main);
            x.WriteAttributeString("horizontal", style.Side switch { CellSide.End => style.IsRightToLeft ? "left" : "right", CellSide.Center => "center", _ => "general" });
            x.WriteAttributeString("vertical", "top");
            if (style.IsLong) x.WriteAttributeString("wrapText", "1");
            x.WriteEndElement();
            x.WriteEndElement();
        }
        x.WriteEndElement();
        x.WriteEndElement();
    }

    private static void WriteSheet(XmlWriter x, ReadPage page, CellStyle[] styles)
    {
        x.WriteStartElement("worksheet", Main);
        x.WriteStartElement("sheetPr", Main);
        Element(x, "pageSetUpPr", ("fitToPage", "1"));
        x.WriteEndElement();
        x.WriteStartElement("sheetViews", Main);
        x.WriteStartElement("sheetView", Main);
        if (page.IsRightToLeft) x.WriteAttributeString("rightToLeft", "1");
        x.WriteAttributeString("workbookViewId", "0");
        x.WriteEndElement();
        x.WriteEndElement();

        var widths = page.Widths;
        if (widths.Length > 0)
        {
            x.WriteStartElement("cols", Main);
            for (var i = 0; i < widths.Length; i++)
                Element(x, "col", ("min", Number(i + 1)), ("max", Number(i + 1)), ("width", Number(widths[i])), ("customWidth", "1"));
            x.WriteEndElement();
        }

        x.WriteStartElement("sheetData", Main);
        for (var i = 0; i < page.Rows.Count; i++)
        {
            x.WriteStartElement("row", Main);
            x.WriteAttributeString("r", Number(i + 1));
            for (var j = 0; j < page.Rows[i].Length; j++)
                if (page.Rows[i][j] is { } cell) WriteCell(x, cell, $"{ColumnName(j)}{i + 1}", Array.IndexOf(styles, CellStyle.Of(cell)) + 1);
            x.WriteEndElement();
        }
        x.WriteEndElement();
        Element(x, "pageSetup", ("orientation", "portrait"), ("fitToWidth", "1"), ("fitToHeight", "0"));
        x.WriteEndElement();
    }

    private static void WriteCell(XmlWriter x, ReadCell cell, string place, int style)
    {
        x.WriteStartElement("c", Main);
        x.WriteAttributeString("r", place);
        x.WriteAttributeString("s", Number(style));
        if (cell.Number is { } number) x.WriteElementString("v", Main, number.Value.ToString(CultureInfo.InvariantCulture));
        else if (cell.Text.Length > 0)
        {
            x.WriteAttributeString("t", "inlineStr");
            x.WriteStartElement("is", Main);
            x.WriteStartElement("t", Main);
            x.WriteAttributeString("xml", "space", null, "preserve");
            x.WriteString(cell.Text);
            x.WriteEndElement();
            x.WriteEndElement();
        }
        x.WriteEndElement();
    }

    private static string FormatOf(NumberLook look)
    {
        var digits = (look.IsGrouped ? "#,##0" : "0") + (look.Decimals > 0 ? "." + new string('0', look.Decimals) : "");
        return look.IsPercentage ? $"{digits}%" : $"{Quote(look.Before)}{digits}{Quote(look.After)}";

        static string Quote(string text) => text.Length > 0 ? $"\"{text}\"" : "";
    }

    /// <summary>A, B, … Z, AA, AB…</summary>
    private static string ColumnName(int index) => (index >= 26 ? ColumnName(index / 26 - 1) : "") + (char)('A' + index % 26);

    private static void Start(XmlWriter x, string name, int count)
    {
        x.WriteStartElement(name, Main);
        x.WriteAttributeString("count", Number(count));
    }

    private static void Element(XmlWriter x, string name, params (string Name, string Value)[] attributes)
    {
        x.WriteStartElement(name);
        foreach (var (key, value) in attributes) x.WriteAttributeString(key, value);
        x.WriteEndElement();
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
