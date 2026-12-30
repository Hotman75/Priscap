using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using PrinterApp.Documents;
using PrinterApp.Editing.Tests.Tools;
using PrinterApp.Export.Tests.Tools;

namespace PrinterApp.Export.Tests;

/// <summary>The formats that know a heading, a list and a table.</summary>
public sealed class StructuredTextTests : ExportTest
{
    private static readonly XNamespace H = "http://www.w3.org/1999/xhtml";
    private static readonly XNamespace O = "http://www.idpf.org/2007/opf";
    private static readonly XNamespace D = "http://purl.org/dc/elements/1.1/";

    private static IReadOnlyList<PageWord> Report => new Typed()
        .Line("Garden club", 70, 60, 22)
        .Line("Minutes of the meeting", 70, 100, 15)
        .Line("The meeting opened at nine with all the members around the table.", 70, 140)
        .Line("• Water the roses", 70, 180)
        .Line("• Buy seeds", 70, 200)
        .Line("Item", 70, 240).Line("Price", 300, 240)
        .Line("Seeds", 70, 260).Line("4.50", 300, 260)
        .Line("Total", 70, 280).Line("4.50", 300, 280)
        .Line("See you soon.", 70, 330).Words;

    private byte[] Write(TextFormat format, params IReadOnlyList<PageWord>[] words)
    {
        using var work = Scan(words.Length);
        using var document = work.Open();
        var file = new MemoryStream();
        TextExporter.Write(document, words, format, new("Garden <club>", "en"), file, Token);
        return file.ToArray();
    }

    private string Markdown(params IReadOnlyList<PageWord>[] words) => Encoding.UTF8.GetString(Write(TextFormat.Markdown, words)).ReplaceLineEndings("\n");

    [Fact]
    public void Markdown_marks_the_headings_the_list_and_the_table()
    {
        Assert.Equal(
            """
            # Garden club

            ## Minutes of the meeting

            The meeting opened at nine with all the members around the table.

            - Water the roses
            - Buy seeds

            | Item | Price |
            | --- | --- |
            | Seeds | 4.50 |
            | Total | 4.50 |

            See you soon.

            """.ReplaceLineEndings("\n"), Markdown(Report));
    }

    [Theory]
    [InlineData("2 * 3 [note] a_b _c_", @"2 \* 3 \[note\] a_b \_c\_")]
    [InlineData("# 12 rue", @"\# 12 rue")]
    [InlineData("2026. A good year", @"2026\. A good year")]
    [InlineData("+ 5", @"\+ 5")]
    [InlineData("<b> &amp; R&D", @"\<b> \&amp; R&D")]
    [InlineData("10~20", @"10\~20")]
    [InlineData("- 5 degrees", @"\- 5 degrees")]
    [InlineData("* Without tax", @"\* Without tax")]
    [InlineData("-5 degrees, C#", "-5 degrees, C#")]
    public void Markdown_does_not_take_what_is_on_the_page_for_its_own_signs(string text, string expected) =>
        Assert.Equal(expected + "\n", Markdown(new Typed().Line(text, 70, 100).Words));

    [Fact]
    public void A_numbered_list_keeps_its_numbers()
    {
        var words = new Typed().Line("3. Third", 70, 100).Line("4. Fourth", 70, 120).Line("6. Sixth", 70, 140).Words;

        Assert.Equal("3. Third\n4. Fourth\n\n6) Sixth\n", Markdown(words));
        var items = Page(words).Descendants(H + "li").ToList();
        Assert.Equal([("3", "Third"), (null, "Fourth"), ("6", "Sixth")], items.Select(i => ((string?)i.Attribute("value"), i.Value)));
    }

    [Fact]
    public void Two_lists_in_a_row_each_count_from_their_own_number()
    {
        var words = new Typed().Line("1. One", 70, 100).Line("2. Two", 70, 120).Words;

        Assert.Equal("1. One\n2. Two\n\n1) One\n2) Two\n", Markdown(words, words));
    }

    [Fact]
    public void A_numbered_heading_is_a_heading()
    {
        var words = new Typed().Line("1. Opening", 70, 60, 18).Line("The meeting opened at nine with all the members.", 70, 100).Words;

        Assert.Equal("# 1. Opening\n\nThe meeting opened at nine with all the members.\n", Markdown(words));
    }

    [Fact]
    public void Letters_a_little_larger_on_another_page_make_no_heading()
    {
        var first = new Typed().Line("Minutes", 70, 60, 13).Line("The meeting opened at nine with all the members around the table.", 70, 100).Words;
        var second = new Typed().Line("It closed at noon.", 70, 100, 11.5).Words;

        Assert.EndsWith("\n\nIt closed at noon.\n", Markdown(first, second), StringComparison.Ordinal);
    }

    [Fact]
    public void Text_read_from_the_right_says_so()
    {
        var words = new Typed().LineFromRight("שלום לכולם וברוכים הבאים", 525, 100).Words;

        Assert.Equal("rtl", (string?)Page(words).Descendants(H + "p").Single().Attribute("dir"));
        Assert.Equal("rtl", (string?)Part(Write(TextFormat.Epub, words), "book/package.opf").Element(O + "spine")!.Attribute("page-progression-direction"));
        Assert.Null(Part(Write(TextFormat.Epub, Report), "book/package.opf").Element(O + "spine")!.Attribute("page-progression-direction"));
    }

    [Fact]
    public void A_row_with_fewer_cells_keeps_them_under_their_columns()
    {
        var words = new Typed()
            .Line("Day", 70, 100).Line("From", 200, 100).Line("To", 330, 100)
            .Line("Monday", 70, 120).Line("18:00", 330, 120).Words;

        Assert.Equal("| Day | From | To |\n| --- | --- | --- |\n| Monday |  | 18:00 |\n", Markdown(words));
    }

    [Fact]
    public void Text_of_one_size_has_no_heading() =>
        Assert.DoesNotContain("#", Markdown(new Typed().Line("One", 70, 100).Line("Two", 70, 150).Words), StringComparison.Ordinal);

    [Fact]
    public void A_web_page_says_its_title_and_its_language()
    {
        var page = Page(Report);

        Assert.Equal(("en", "Garden <club>"), ((string?)page.Attribute("lang"), page.Descendants(H + "title").Single().Value));
        Assert.Equal(["h1", "h2", "p", "ul", "table", "p"], page.Element(H + "body")!.Elements().Select(e => e.Name.LocalName));
        Assert.Equal(3, page.Descendants(H + "tr").Count());
    }

    [Fact]
    public void A_web_page_never_closes_an_empty_cell_the_way_of_xml()
    {
        var words = new Typed().Line("Day", 70, 100).Line("From", 200, 100).Line("To", 330, 100).Line("Monday", 70, 120).Line("18:00", 330, 120).Words;

        Assert.Contains("<td></td>", Encoding.UTF8.GetString(Write(TextFormat.WebPage, words)), StringComparison.Ordinal);
    }

    [Fact]
    public void A_book_lists_its_headings()
    {
        var file = Write(TextFormat.Epub, Report);

        Assert.Equal("mimetypeapplication/epub+zip", Encoding.ASCII.GetString(file, 30, 28));
        var package = Part(file, "book/package.opf");
        Assert.Equal(("Garden <club>", "en"), (package.Descendants(D + "title").Single().Value, package.Descendants(D + "language").Single().Value));
        Assert.Equal(2, package.Descendants(O + "item").Count());
        var links = Part(file, "book/nav.xhtml").Descendants(H + "a").Select(a => (string?)a.Attribute("href")).ToList();
        Assert.Equal(["text.xhtml#h1", "text.xhtml#h2"], links);
        var ids = Part(file, "book/text.xhtml").Descendants().Attributes("id").Select(i => "text.xhtml#" + i.Value);
        Assert.Equal(links, ids);
    }

    [Fact]
    public void A_book_without_headings_lists_its_title() =>
        Assert.Equal("Garden <club>", Part(Write(TextFormat.Epub, new Typed().Line("One", 70, 100).Words), "book/nav.xhtml").Descendants(H + "a").Single().Value);

    private XElement Page(IReadOnlyList<PageWord> words) => XElement.Parse(Encoding.UTF8.GetString(Write(TextFormat.WebPage, words)).Replace("<!DOCTYPE html>", "", StringComparison.Ordinal));

    private static XElement Part(byte[] file, string name)
    {
        using var zip = new ZipArchive(new MemoryStream(file));
        using var part = zip.GetEntry(name)!.Open();
        return XElement.Load(part);
    }
}
