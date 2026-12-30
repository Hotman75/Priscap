using System.Text;
using System.Xml.Linq;
using PrinterApp.Documents;
using PrinterApp.Export.Tests.Tools;
using PrinterApp.Imaging;

namespace PrinterApp.Export.Tests;

/// <summary>What the picture of a page adds to its text: the dots of its lists, and its bold letters.</summary>
public sealed class WordLookTests : ExportTest
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly XNamespace T = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
    private static readonly XNamespace H = "http://www.w3.org/1999/xhtml";

    private const string Body = "The meeting opened at nine with all the members around the table.";

    private byte[] Write(TextFormat format, IReadOnlyList<PageWord> words)
    {
        using var work = Store().Create("Sheet");
        work.Add(new MemoryStream(Drawn.Blank()), cancellation: Token);
        using var document = work.Open();
        var file = new MemoryStream();
        TextExporter.Write(document, [words], format, new("Garden", "en"), file, Token);
        return file.ToArray();
    }

    private string Markdown(IReadOnlyList<PageWord> words) => Encoding.UTF8.GetString(Write(TextFormat.Markdown, words)).ReplaceLineEndings("\n").Trim();

    private static XDocument Part(byte[] file, string name)
    {
        using var archive = new System.IO.Compression.ZipArchive(new MemoryStream(file));
        using var part = archive.GetEntry(name)!.Open();
        return XDocument.Load(part);
    }

    [Theory]
    [InlineData("Arial", 8)]
    [InlineData("Arial", 11)]
    [InlineData("Times New Roman", 11)]
    [InlineData("Calibri", 11)]
    [InlineData("Verdana", 9)]
    [InlineData("Trebuchet MS", 11)]
    [InlineData("Courier New", 11)]
    public void A_line_in_bold_letters_is_told_from_the_others(string family, float size)
    {
        using var page = new Drawn(family);
        page.Line("Works of the spring", 70, 100, size, isBold: true).Line(Body, 70, 130, size).Line("Bring your own tools and gloves", 70, 130 + size * 1.25f, size);

        Assert.Equal($"# Works of the spring\n\n{Body} Bring your own tools and gloves", Markdown(page.See()));
    }

    [Theory]
    [InlineData("Arial")]
    [InlineData("Times New Roman")]
    [InlineData("Georgia")]
    public void Letters_of_any_size_are_not_bold_when_they_are_only_larger(string family)
    {
        using var page = new Drawn(family);
        page.Line("Garden club", 70, 70, 24).Line(Body, 70, 110).Line("ILLUSTRATION", 70, 140).Line("minimum", 70, 170, 9).Line("Bring your own tools and gloves", 70, 200, 14);

        Assert.Empty(Part(Write(TextFormat.Word, page.See()), "word/document.xml").Descendants(W + "r").Where(r => r.Descendants(W + "b").Any()).Select(r => r.Value));
    }

    [Fact]
    public void Each_format_keeps_the_bold_letters()
    {
        using var page = new Drawn();
        var words = page.Line(Body, 70, 100).Line("The gate stays closed on Sunday.", 70, 130, isBold: true).Line("Bring your own tools and gloves", 70, 160)
            .Line("Total", 70, 200, isBold: true).Line("Paid by the members", 300, 200).See(PixelFormat.Rgb24);

        Assert.Contains("\n**The gate stays closed on Sunday.**\n", Markdown(words), StringComparison.Ordinal);
        Assert.Equal(["The gate stays closed on Sunday.", "Total"],
            Part(Write(TextFormat.Word, words), "word/document.xml").Descendants(W + "r").Where(r => r.Descendants(W + "b").Any()).Select(r => r.Value));
        Assert.Equal(["The gate stays closed on Sunday.", "Total"], Part(Write(TextFormat.OpenDocument, words), "content.xml").Descendants(T + "span").Select(s => s.Value));
        Assert.Equal(["The gate stays closed on Sunday.", "Total"],
            Part(Write(TextFormat.Slides, words), "ppt/slides/slide1.xml").Descendants(A + "r").Where(r => (string?)r.Element(A + "rPr")!.Attribute("b") == "1").Select(r => r.Value));
        Assert.Equal(["The gate stays closed on Sunday."], XDocument.Parse(Encoding.UTF8.GetString(Write(TextFormat.WebPage, words))).Descendants(H + "strong").Select(s => s.Value));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(2.5f, true)]
    [InlineData(4, false)]
    public void The_dots_of_a_list_are_found(float size, bool isRound)
    {
        using var page = new Drawn();
        page.Line(Body, 70, 100);
        foreach (var (text, foot) in new[] { ("Water the roses", 130f), ("Buy seeds", 146f), ("Paint the gate", 162f) })
            page.Mark(75, foot - 4, size, isRound: isRound).Line(text, 88, foot);

        Assert.Equal($"{Body}\n\n- Water the roses\n- Buy seeds\n- Paint the gate", Markdown(page.See()));
    }

    [Fact]
    public void The_dot_of_an_item_does_not_become_a_word_of_the_page()
    {
        using var page = new Drawn();
        var words = page.Mark(75, 126, 4).Line("Water the roses", 88, 130).See();

        Assert.Equal(["Water", "the", "roses"], words.Select(w => w.Text));
        Assert.Equal([73 / 595.0, null, null], words.Select(w => w.Dot is { } dot ? Math.Round(dot, 2) == Math.Round(73 / 595.0, 2) ? 73 / 595.0 : dot : (double?)null));
    }

    [Fact]
    public void An_item_without_tall_letters_has_the_size_of_the_others()
    {
        using var page = new Drawn();
        page.Line(Body, 70, 100).Line("Bring your own tools and gloves", 70, 116);
        foreach (var (text, foot) in new[] { ("our own resources", 140f), ("new roses", 156f), ("Paint the gate", 172f) })
            page.Mark(75, foot - 4, 4).Line(text, 88, foot);

        var document = Part(Write(TextFormat.Word, page.See()), "word/document.xml");
        Assert.Single(document.Descendants(W + "r").Select(r => (string?)r.Descendants(W + "sz").FirstOrDefault()?.Attribute(W + "val")).Distinct());
        Assert.Empty(document.Descendants(W + "b"));
        Assert.Contains("- our own resources\n- new roses\n- Paint the gate", Markdown(page.See()), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("– now or never –")]
    [InlineData("and so on…")]
    [InlineData("nous sommes venus")]
    public void A_line_whose_height_misleads_is_not_bold(string text)
    {
        using var page = new Drawn();
        page.Line(Body, 70, 100).Line(text, 70, 116).Line("Bring your own tools and gloves", 70, 132);

        Assert.Empty(Part(Write(TextFormat.Word, page.See()), "word/document.xml").Descendants(W + "b"));
    }

    [Fact]
    public void A_dot_in_a_row_starts_its_own_cell()
    {
        using var page = new Drawn();
        page.Line(Body, 70, 100);
        foreach (var (day, text, foot) in new[] { ("Monday", "Water the roses", 130f), ("Sunday", "Paint the gate", 146f) })
            page.Line(day, 70, foot).Mark(126, foot - 4, 4).Line(text, 137, foot);

        Assert.EndsWith("| Monday | • Water the roses |\n| --- | --- |\n| Sunday | • Paint the gate |", Markdown(page.See()), StringComparison.Ordinal);
    }

    [Fact]
    public void Several_lines_in_bold_letters_are_a_text_and_not_a_heading()
    {
        using var page = new Drawn();
        page.Line(Body, 70, 100).Line("The gate stays closed on Sunday", 70, 130, isBold: true).Line("Ask the keeper for the key", 70, 160, isBold: true)
            .Line("Bring your own tools and gloves", 70, 190);

        Assert.Equal($"{Body}\n\n**The gate stays closed on Sunday**\n\n**Ask the keeper for the key**\n\nBring your own tools and gloves", Markdown(page.See()));
    }

    [Fact]
    public void The_bold_letters_of_lists_and_tables_are_kept()
    {
        using var page = new Drawn();
        var words = page.Line(Body, 70, 100).Line("Bring your own tools and gloves", 70, 130)
            .Mark(75, 156, 4).Line("Water the roses", 88, 160, isBold: true).Mark(75, 172, 4).Line("Paint the gate", 88, 176)
            .Line("Plant", 70, 210, isBold: true).Line("Price", 300, 210, isBold: true).Line("Seeds", 70, 226).Line("Twelve", 300, 226, isBold: true).See();

        Assert.EndsWith("- **Water the roses**\n- Paint the gate\n\n| Plant | Price |\n| --- | --- |\n| Seeds | **Twelve** |", Markdown(words), StringComparison.Ordinal);
        Assert.Equal(["Water the roses", "Plant", "Price", "Twelve"],
            XDocument.Parse(Encoding.UTF8.GetString(Write(TextFormat.WebPage, words))).Descendants(H + "strong").Select(s => s.Value));
    }

    [Fact]
    public void An_item_that_starts_with_a_number_has_its_dot_on_the_side_of_its_page()
    {
        using var page = new Drawn();
        page.Mark(320, 96, 4).Line("12", 295, 100).Line("ורדים", 250, 100).Line("שלום לכולם", 200, 140);

        Assert.NotNull(page.See().Single(w => w.Text == "12").Dot);
    }

    [Fact]
    public void A_mark_that_is_no_dot_does_not_start_a_list()
    {
        using var page = new Drawn();
        page.Mark(75, 96, 8, isRound: false, isHollow: true).Line("A box to tick", 88, 100)
            .Mark(75, 126, 9, 1.2f, isRound: false).Line("A dash or a line", 88, 130)
            .Mark(75, 159.3f, 1.5f).Line("A full stop", 88, 160)
            .Mark(75, 186, 0.8f).Line("A speck of dust", 88, 190)
            .Mark(75, 216, 4).Mark(81, 216, 4).Line("Two dots", 88, 220)
            .Mark(75, 246, 4, 60, isRound: false).Line("The edge of a frame", 88, 250);

        Assert.All(page.See(), w => Assert.Null(w.Dot));
    }
}
