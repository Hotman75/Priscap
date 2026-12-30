using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using PrinterApp.Documents;
using PrinterApp.Editing.Tests.Tools;
using PrinterApp.Export.Tests.Tools;

namespace PrinterApp.Export.Tests;

public sealed class SlidesFileTests : ExportTest
{
    private static readonly XNamespace P = "http://schemas.openxmlformats.org/presentationml/2006/main";
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";

    private byte[] Write(params IReadOnlyList<PageWord>[] words)
    {
        using var work = Scan(words.Length);
        using var document = work.Open();
        var file = new MemoryStream();
        TextExporter.Write(document, words, TextFormat.Slides, new("Letter", "en"), file, Token);
        return file.ToArray();
    }

    private static XElement Part(byte[] file, string name)
    {
        using var zip = new ZipArchive(new MemoryStream(file));
        using var part = zip.GetEntry(name)!.Open();
        return XElement.Load(part);
    }

    private static List<XElement> Boxes(byte[] file, int slide = 1) => [.. Part(file, $"ppt/slides/slide{slide}.xml").Descendants(P + "sp")];

    private static string TextOf(XElement box) => string.Concat(box.Descendants(A + "t").Select(t => t.Value));

    private static double Of(XElement box, string element, string name) =>
        double.Parse(box.Descendants(A + element).First().Attribute(name)!.Value, CultureInfo.InvariantCulture);

    [Fact]
    public void Each_page_is_a_slide_of_its_shape()
    {
        var file = Write(new Typed().Line("First", 70, 100).Words, [], new Typed().Line("Third", 70, 100).Words);

        Assert.Equal((1, 0, 1), (Boxes(file).Count, Boxes(file, 2).Count, Boxes(file, 3).Count));
        var show = Part(file, "ppt/presentation.xml");
        Assert.Equal(3, show.Descendants(P + "sldId").Count());
        using var work = Scan(1);
        using var document = work.Open();
        var (page, size) = (document.GetPageSize(0), show.Element(P + "sldSz")!);
        Assert.Equal(page.Width / page.Height, (double)size.Attribute("cx")! / (double)size.Attribute("cy")!, 2);
    }

    [Fact]
    public void Every_part_that_is_named_is_there()
    {
        using var zip = new ZipArchive(new MemoryStream(Write(new Typed().Line("First", 70, 100).Words, [])));
        List<string> names = [.. zip.Entries.Select(e => "/" + e.FullName)];
        foreach (var entry in zip.Entries)
        {
            using var part = entry.Open();
            var root = XElement.Load(part);
            if (entry.FullName == "[Content_Types].xml")
            {
                foreach (var name in root.Elements().Select(e => (string?)e.Attribute("PartName")).OfType<string>()) Assert.Contains(name, names);
            }
            else if (entry.FullName.EndsWith(".rels", StringComparison.Ordinal))
            {
                // Links are told from the folder that holds the part they belong to.
                var folder = new Uri("file:///" + entry.FullName.Replace("_rels/", "", StringComparison.Ordinal));
                foreach (var target in root.Elements().Select(e => (string)e.Attribute("Target")!)) Assert.Contains(new Uri(folder, target).AbsolutePath, names);
            }
        }
    }

    [Fact]
    public void Texts_stand_where_they_are_on_the_page_and_each_cell_apart()
    {
        var file = Write(new Typed().Line("Item", 70, 100).Line("Price", 400, 100).Line("Thanks", 70, 400).Words);

        var boxes = Boxes(file);
        Assert.Equal(["Item", "Price", "Thanks"], boxes.Select(TextOf));
        var width = (double)Part(file, "ppt/presentation.xml").Element(P + "sldSz")!.Attribute("cx")!;
        Assert.Equal([70 / 595.0, 400 / 595.0, 70 / 595.0], boxes.Select(b => Of(b, "off", "x") / width), (a, b) => Math.Abs(a - b) < 0.01);
        Assert.Equal(Of(boxes[0], "off", "y"), Of(boxes[1], "off", "y"));
        Assert.True(Of(boxes[2], "off", "y") > Of(boxes[0], "off", "y") + Of(boxes[0], "ext", "cy"));
        Assert.All(boxes, b => Assert.Equal("none", (string?)b.Descendants(A + "bodyPr").Single().Attribute("wrap")));
    }

    [Fact]
    public void The_lines_of_a_paragraph_are_one_text_that_wraps()
    {
        var box = Assert.Single(Boxes(Write(new Typed().Line("The paper came in the morning and", 70, 100).Line("the ink in the afternoon of that day", 70, 114).Words)));

        Assert.Equal("The paper came in the morning and the ink in the afternoon of that day", TextOf(box));
        Assert.Equal("square", (string?)box.Descendants(A + "bodyPr").Single().Attribute("wrap"));
        Assert.Single(box.Descendants(A + "spcPts"));
    }

    [Fact]
    public void Text_read_from_the_right_stays_on_the_right()
    {
        var file = Write(new Typed().LineFromRight("שלום עולם", 525, 100).Words);

        var box = Assert.Single(Boxes(file));
        var width = (double)Part(file, "ppt/presentation.xml").Element(P + "sldSz")!.Attribute("cx")!;
        Assert.Equal(525 / 595.0, (Of(box, "off", "x") + Of(box, "ext", "cx")) / width, 2);
        Assert.Equal(("r", "1"), ((string?)box.Descendants(A + "pPr").Single().Attribute("algn"), (string?)box.Descendants(A + "pPr").Single().Attribute("rtl")));
    }

    [Fact]
    public void The_lines_after_a_number_do_not_go_under_it()
    {
        var box = Assert.Single(Boxes(Write(new Typed().Line("1. The paper came in the morning and", 70, 100).Line("the ink in the afternoon of that day", 84, 114).Words)));

        var paragraph = box.Descendants(A + "pPr").Single();
        var (margin, indent) = ((double)paragraph.Attribute("marL")!, (double)paragraph.Attribute("indent")!);
        Assert.True(margin > 0);
        Assert.Equal(-margin, indent);
    }

    [Fact]
    public void A_page_that_leans_keeps_its_text_at_its_height()
    {
        const double lean = 0.035;
        var words = new Typed().Line("Paid in full on Monday", 230, 400).Words;
        List<PageWord> leaning = [.. words.Select(w => new PageWord(w.Text, Lean(w.Start), Lean(w.End), Lean(w.Top)))];

        var (straight, tilted) = (Assert.Single(Boxes(Write(words))), Assert.Single(Boxes(Write(leaning))));

        Assert.Equal(Of(straight, "off", "y") / 12700, Of(tilted, "off", "y") / 12700, 0.5);

        static PagePoint Lean(PagePoint p) => new(p.X, p.Y + (p.X - 0.5) * Typed.Page.Width * lean / Typed.Page.Height);
    }

    [Fact]
    public void A_page_of_another_shape_is_whole_and_in_the_middle()
    {
        using var work = Scan(1);
        work.Add(new MemoryStream(Noise(1400, 700)), cancellation: Token);
        using var document = work.Open();
        var words = new Typed().Line("Left", 0, 400).Words;
        var file = new MemoryStream();
        TextExporter.Write(document, [words, words], TextFormat.Slides, new("Letter", "en"), file, Token);

        var (first, second) = (Boxes(file.ToArray()).Single(), Boxes(file.ToArray(), 2).Single());
        var height = (double)Part(file.ToArray(), "ppt/presentation.xml").Element(P + "sldSz")!.Attribute("cy")!;
        // The words stand a little above the middle of both pages.
        Assert.Equal(0, Of(second, "off", "x") / 12700, 0.5);
        Assert.InRange(Of(second, "off", "y") / height, 0.45, 0.5);
        Assert.True(Of(second, "rPr", "sz") < Of(first, "rPr", "sz"));
    }
}
