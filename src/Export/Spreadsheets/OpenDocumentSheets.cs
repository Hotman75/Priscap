using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using PrinterApp.Export.Texts;

namespace PrinterApp.Export.Spreadsheets;

/// <summary>A spreadsheet for LibreOffice (OpenDocument 1.3, ISO/IEC 26300), with a sheet for each page.</summary>
internal static class OpenDocumentSheets
{
    private const string Kind = "application/vnd.oasis.opendocument.spreadsheet";
    private const string Names = "urn:oasis:names:tc:opendocument:xmlns:";
    private const string Office = Names + "office:1.0", Style = Names + "style:1.0", Text = Names + "text:1.0", Table = Names + "table:1.0";
    private const string Look = Names + "xsl-fo-compatible:1.0", Digits = Names + "datastyle:1.0", Manifest = Names + "manifest:1.0";

    /// <summary>The name that programs give to the usual paper.</summary>
    private const string Paper = "Default";

    /// <summary>In inches, for a letter.</summary>
    private const double Letter = 0.085;

    public static void Write(IReadOnlyList<ReadPage> pages, Stream output)
    {
        using var file = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        // First and not compressed: programs know the kind of the file from there.
        using (var kind = file.CreateEntry("mimetype", CompressionLevel.NoCompression).Open()) kind.Write(Encoding.ASCII.GetBytes(Kind));
        OfficeFile.AddXml(file, "META-INF/manifest.xml", WriteManifest);
        OfficeFile.AddXml(file, "styles.xml", WritePaper);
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

    /// <summary>Printed, a sheet is as wide as the paper at most.</summary>
    private static void WritePaper(XmlWriter x)
    {
        x.WriteStartElement("office", "document-styles", Office);
        x.WriteAttributeString("xmlns", "style", null, Style);
        x.WriteAttributeString("version", Office, "1.3");
        x.WriteStartElement("automatic-styles", Office);
        x.WriteStartElement("page-layout", Style);
        x.WriteAttributeString("name", Style, "Paper");
        Element(x, "page-layout-properties", Style, ("scale-to-X", Style, "1"), ("scale-to-Y", Style, "0"));
        x.WriteEndElement();
        x.WriteEndElement();
        x.WriteStartElement("master-styles", Office);
        Element(x, "master-page", Style, ("name", Style, Paper), ("page-layout-name", Style, "Paper"));
        x.WriteEndElement();
        x.WriteEndElement();
    }

    private static void WriteContent(XmlWriter x, IReadOnlyList<ReadPage> pages)
    {
        var styles = CellStyle.In(pages);
        int[] widths = [.. pages.SelectMany(p => p.Widths).Distinct()];
        x.WriteStartElement("office", "document-content", Office);
        foreach (var (prefix, name) in new[] { ("style", Style), ("text", Text), ("table", Table), ("fo", Look), ("number", Digits) }) x.WriteAttributeString("xmlns", prefix, null, name);
        x.WriteAttributeString("version", Office, "1.3");

        x.WriteStartElement("automatic-styles", Office);
        foreach (var width in widths)
        {
            StartStyle(x, $"W{width}", "table-column");
            Element(x, "table-column-properties", Style, ("column-width", Style, $"{OfficeFile.Number(width * Letter)}in"));
            x.WriteEndElement();
        }
        foreach (var isRightToLeft in new[] { false, true })
        {
            StartStyle(x, isRightToLeft ? "Right" : "Left", "table");
            x.WriteAttributeString("master-page-name", Style, Paper);
            Element(x, "table-properties", Style, ("writing-mode", Style, isRightToLeft ? "rl-tb" : "lr-tb"));
            x.WriteEndElement();
        }
        for (var i = 0; i < styles.Length; i++)
        {
            if (styles[i].Number is { } look) WriteNumber(x, $"N{i}", look);
            WriteStyle(x, i, styles[i]);
        }
        x.WriteEndElement();

        x.WriteStartElement("body", Office);
        x.WriteStartElement("spreadsheet", Office);
        for (var i = 0; i < pages.Count; i++) WriteSheet(x, pages[i], i + 1, styles);
        x.WriteEndElement();
        x.WriteEndElement();
        x.WriteEndElement();
    }

    private static void WriteNumber(XmlWriter x, string name, NumberLook look)
    {
        x.WriteStartElement(look.IsPercentage ? "percentage-style" : "number-style", Digits);
        x.WriteAttributeString("name", Style, name);
        WriteSign(look.Before);
        Element(x, "number", Digits, ("decimal-places", Digits, Whole(look.Decimals)), ("min-decimal-places", Digits, Whole(look.Decimals)), ("min-integer-digits", Digits, "1"), ("grouping", Digits, look.IsGrouped ? "true" : "false"));
        WriteSign(look.IsPercentage ? "%" : look.After);
        x.WriteEndElement();

        void WriteSign(string sign)
        {
            if (sign.Length > 0) x.WriteElementString("text", Digits, sign);
        }
    }

    private static void WriteStyle(XmlWriter x, int index, CellStyle style)
    {
        StartStyle(x, $"C{index}", "table-cell");
        if (style.Number is not null) x.WriteAttributeString("data-style-name", Style, $"N{index}");
        x.WriteStartElement("table-cell-properties", Style);
        x.WriteAttributeString("vertical-align", Style, "top");
        x.WriteAttributeString("text-align-source", Style, "fix");
        if (style.IsInTable) x.WriteAttributeString("border", Look, "0.5pt solid #bfbfbf");
        if (style.IsDoubtful) x.WriteAttributeString("background-color", Look, $"#{ReadCell.DoubtColor}");
        if (style.IsLong) x.WriteAttributeString("wrap-option", Look, "wrap");
        x.WriteEndElement();
        Element(x, "paragraph-properties", Style, ("text-align", Look, style.Side switch { CellSide.End => "end", CellSide.Center => "center", _ => "start" }));
        x.WriteStartElement("text-properties", Style);
        x.WriteAttributeString("font-family", Look, OfficeFile.Font);
        x.WriteAttributeString("font-size", Look, "11pt");
        if (style.IsBold) x.WriteAttributeString("font-weight", Look, "bold");
        x.WriteEndElement();
        x.WriteEndElement();
    }

    private static void WriteSheet(XmlWriter x, ReadPage page, int number, CellStyle[] styles)
    {
        x.WriteStartElement("table", Table);
        x.WriteAttributeString("name", Table, $"Page {number}");
        x.WriteAttributeString("style-name", Table, page.IsRightToLeft ? "Right" : "Left");
        var widths = page.Widths;
        foreach (var width in widths) Element(x, "table-column", Table, ("style-name", Table, $"W{width}"));
        // A sheet has at least one cell.
        if (widths.Length == 0) Element(x, "table-column", Table);
        if (page.Rows.Count == 0) WriteRow(x, [], styles);
        foreach (var row in page.Rows) WriteRow(x, row, styles);
        x.WriteEndElement();
    }

    private static void WriteRow(XmlWriter x, ReadCell?[] row, CellStyle[] styles)
    {
        x.WriteStartElement("table-row", Table);
        if (row.Length == 0) Element(x, "table-cell", Table);
        foreach (var cell in row)
        {
            x.WriteStartElement("table-cell", Table);
            if (cell is not null)
            {
                x.WriteAttributeString("style-name", Table, $"C{Array.IndexOf(styles, CellStyle.Of(cell))}");
            }
            if (cell is { Text.Length: > 0 })
            {
                x.WriteAttributeString("value-type", Office, cell.Number is not { } known ? "string" : known.Look.IsPercentage ? "percentage" : "float");
                if (cell.Number is { } number) x.WriteAttributeString("value", Office, number.Value.ToString(CultureInfo.InvariantCulture));
                x.WriteElementString("p", Text, cell.Text);
            }
            x.WriteEndElement();
        }
        x.WriteEndElement();
    }

    private static void StartStyle(XmlWriter x, string name, string family)
    {
        x.WriteStartElement("style", Style);
        x.WriteAttributeString("name", Style, name);
        x.WriteAttributeString("family", Style, family);
    }

    private static void Element(XmlWriter x, string name, string space, params (string Name, string Space, string Value)[] attributes)
    {
        x.WriteStartElement(name, space);
        foreach (var (key, of, value) in attributes) x.WriteAttributeString(key, of, value);
        x.WriteEndElement();
    }

    private static string Whole(int value) => value.ToString(CultureInfo.InvariantCulture);
}
