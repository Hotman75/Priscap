using System.Text;
using System.Xml;
using System.Xml.Linq;
using PrinterApp.Export;

namespace PrinterApp.WebPages.Html;

/// <summary>A web page in one file, that needs nothing from elsewhere and runs nothing.</summary>
internal static class WebFile
{
    private const string BaseStyle = """
        *{box-sizing:border-box}
        body{margin:0;background:#fff}
        h1,h2,h3,p{margin:0;font-size:inherit;line-height:1.35;overflow-wrap:break-word}
        img{display:block}
        .over{position:absolute;inset:0;width:100%;height:100%;fill:transparent}
        table{width:100%;border-collapse:collapse}
        label{display:block}
        input,textarea,button{font:inherit;color:inherit}
        input[type=text],textarea{display:block;width:100%;padding:8px;background:#fff}
        button{cursor:pointer;padding:0 16px}
        a{text-decoration:none}
        a:hover{text-decoration:underline}
        section+section{break-before:page}
        """;

    /// <summary>Columns go one under the other on a phone, where nothing is left to draw a line between.</summary>
    private const string NarrowStyle = "@media (max-width:640px){[class^=grid]{grid-template-columns:1fr!important}"
        + "[class^=between]{border:0!important;padding:0!important}}";

    /// <param name="pages">A body alone, or a section for each page.</param>
    public static void Write(IReadOnlyList<XElement> pages, StyleSheet styles, TextDetails details, Stream output)
    {
        var body = pages is [{ Name.LocalName: "body" } alone] ? alone : Element.Of("body", null, Element.Of("main", null, [.. pages]));
        var page = new XElement("html", Element.Attribute("lang", details.Language),
            new XElement("head",
                Element.Void("meta", null, Element.Attribute("charset", "utf-8")),
                Element.Void("meta", null, Element.Attribute("name", "viewport"), Element.Attribute("content", "width=device-width, initial-scale=1")),
                Element.Of("title", null, details.Title),
                Element.Of("style", null, $"\n{BaseStyle.ReplaceLineEndings("\n")}\n{styles.Rules}\n{NarrowStyle}\n")),
            body);
        using var writer = XmlWriter.Create(output, new() { Encoding = new UTF8Encoding(false), OmitXmlDeclaration = true, CloseOutput = false, Indent = true, IndentChars = " ", NewLineChars = "\n" });
        writer.WriteDocType("html", null, null, null);
        page.WriteTo(writer);
    }
}
