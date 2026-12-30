using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace PrinterApp.Export.Texts;

/// <summary>What the files of text editors have in common: parts in XML, held in one compressed file.</summary>
internal static class OfficeFile
{
    /// <summary>As wide as the letters of LibreOffice where it is missing.</summary>
    public const string Font = "Arial";

    public static void AddXml(ZipArchive file, string name, Action<XmlWriter> write)
    {
        using var part = file.CreateEntry(name, CompressionLevel.Optimal).Open();
        using var xml = XmlWriter.Create(part, new() { Encoding = new UTF8Encoding(false) });
        xml.WriteStartDocument(true);
        write(xml);
    }

    public static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Without the few signs that XML refuses.</summary>
    public static string Clean(string text)
    {
        var clean = new StringBuilder(text.Length);
        // A half of a pair comes out as the sign for an unknown one.
        foreach (var rune in text.EnumerateRunes())
            if (!rune.IsBmp || XmlConvert.IsXmlChar((char)rune.Value)) clean.Append(rune.ToString());
        return clean.ToString();
    }
}
