using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using PrinterApp.Documents;
using PrinterApp.Editing.Tests.Tools;
using PrinterApp.Export.Tests.Tools;

namespace PrinterApp.Export.Tests;

public sealed class TextFileTests : ExportTest
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace T = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
    private static readonly XNamespace S = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";

    private byte[] Write(TextFormat format, params IReadOnlyList<PageWord>[] words)
    {
        using var work = Scan(words.Length);
        using var document = work.Open();
        var file = new MemoryStream();
        TextExporter.Write(document, words, format, new("Letter", "en"), file, Token);
        return file.ToArray();
    }

    private static XElement Part(byte[] file, string name)
    {
        using var zip = new ZipArchive(new MemoryStream(file));
        using var part = zip.GetEntry(name)!.Open();
        return XElement.Load(part);
    }

    [Fact]
    public void Word_gets_the_text_of_each_page_and_its_size()
    {
        var file = Write(TextFormat.Word, new Typed().Line("Paper & ink", 70, 100).Line("4.50", 400, 100).Words, [], new Typed().Line("Third", 70, 100).Words);

        var body = Part(file, "word/document.xml").Element(W + "body")!;
        Assert.Equal(["Paper & ink4.50", "", "Third"], body.Elements(W + "p").Select(p => string.Concat(p.Descendants(W + "t").Select(t => t.Value))));
        Assert.Equal((1, 3), (body.Descendants(W + "tab").Count(t => t.Parent!.Name == W + "r"), body.Descendants(W + "sectPr").Count()));
        Assert.Equal(W + "sectPr", body.Elements().Last().Name);
        foreach (var name in (string[])["[Content_Types].xml", "_rels/.rels", "word/_rels/document.xml.rels", "word/styles.xml"]) Assert.NotNull(Part(file, name));
    }

    [Fact]
    public void LibreOffice_gets_the_text_of_each_page_and_knows_the_file_from_its_first_bytes()
    {
        var file = Write(TextFormat.OpenDocument, new Typed().Line("First", 70, 100).Words, [], new Typed().Line("Third", 70, 100).Words);

        Assert.Equal("mimetypeapplication/vnd.oasis.opendocument.text", Encoding.ASCII.GetString(file, 30, 47));
        var content = Part(file, "content.xml");
        Assert.Equal(["First", "", "Third"], content.Descendants(T + "p").Select(p => p.Value));
        Assert.Equal(["M0", "M1", "M2"], content.Descendants(S + "style").Select(s => (string?)s.Attribute(S + "master-page-name")));
        Assert.Equal(3, Part(file, "styles.xml").Descendants(S + "master-page").Count());
    }

    [Fact]
    public void LibreOffice_gets_an_indent_on_the_side_where_the_text_starts()
    {
        var file = Write(TextFormat.OpenDocument, new Typed()
            .LineFromRight("שלום לכולם היום אנחנו נפגשים בגינה המשותפת כדי לדבר על העבודות", 525, 100)
            .LineFromRight("של האביב ועל התקציב לשנה הבאה וגם על הזרעים", 525, 116)
            .LineFromRight("פסקה שנייה מוזחת כולה", 450, 170).Words);

        XNamespace look = "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";
        var indents = Part(file, "content.xml").Descendants(S + "paragraph-properties").Select(p => ((string?)p.Attribute(look + "margin-left"))!);
        Assert.Contains(indents, i => i != "0pt");
    }

    [Fact]
    public void Plain_text_has_a_line_for_each_paragraph()
    {
        var file = Write(TextFormat.Plain, new Typed().Line("Paper", 70, 100).Line("4.50 €", 400, 100).Line("Bye", 70, 150).Words, new Typed().Line("Second", 70, 100).Words);

        Assert.Equal("Paper\t4.50 €\r\n\r\nBye\r\n\r\nSecond\r\n", Encoding.UTF8.GetString(file));
    }

    [Theory]
    [InlineData(TextFormat.Word), InlineData(TextFormat.OpenDocument)]
    public void Signs_that_a_file_cannot_hold_are_left_out(TextFormat format)
    {
        var file = Write(format, (PageWord[])[new("A\u0001\uFFFF\uD800B😀", new(0.1, 0.2), new(0.3, 0.2), new(0.1, 0.17))]);

        var text = format == TextFormat.Word ? Part(file, "word/document.xml") : Part(file, "content.xml");
        Assert.Equal("A\uFFFDB😀", text.Value);
    }
}
