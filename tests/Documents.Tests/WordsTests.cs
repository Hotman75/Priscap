using PrinterApp.Documents.Pdf.Writing;
using PrinterApp.Documents.Tests.Tools;

namespace PrinterApp.Documents.Tests;

/// <summary>Words laid over a page: not seen, but found.</summary>
public sealed class WordsTests
{
    private static readonly PageSize Sheet = new(595, 842);

    [Fact]
    public void Words_are_found_line_by_line()
    {
        var file = Write([At("Le", 0.1, 0.10), At("reçu", 0.2, 0.10), At("nº", 0.4, 0.10), At("Total", 0.1, 0.15), At("12,50", 0.3, 0.15), At("€", 0.5, 0.15)]);
        Assert.Equal(["Le reçu nº", "Total 12,50 €"], Lines(file));
    }

    [Theory]
    [InlineData("Żółć ĳ Ångström")]
    [InlineData("Договор Ελληνικά")]
    [InlineData("𝒜 😀 ﬁn")]
    public void Every_language_can_be_written(string text)
    {
        var words = text.Split(' ').Select((w, i) => At(w, 0.1 + 0.25 * i, 0.3)).ToArray();
        Assert.Equal(text.Replace("ﬁ", "fi", StringComparison.Ordinal), Lines(Write(words)).Single().Replace("ﬁ", "fi", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("فاتورة")]
    [InlineData("חשבונית")]
    [InlineData("فاتورة12")]
    [InlineData("١٢٣")]
    [InlineData("2026")]
    public void A_word_is_found_in_the_order_it_is_read(string word)
    {
        // The space after it is on the side where the reading goes on.
        List<PdfText.Sign> signs = [.. PdfText.ReadSigns(Write([At(word, 0.4, 0.3, 0.2, 0.02)])).Where(s => !char.IsWhiteSpace(s.Character))];
        Assert.Equal(word, string.Concat(signs.Select(s => s.Character)));
        AssertNear(0.4 * 595, signs.Min(s => s.Left));
        AssertNear(0.6 * 595, signs.Max(s => s.Right));
        AssertNear(0.3 * 842, signs[0].Bottom);
    }

    [Fact]
    public void Words_written_without_spaces_stay_so()
    {
        PageWord[] words = [.. "請求書合計".Select((c, i) => At(c.ToString(), 0.1 + 0.03 * i, 0.3, 0.03, 0.021, isFollowedBySpace: false))];
        Assert.Equal(["請求書合計"], Lines(Write(words)));
    }

    [Fact]
    public void A_word_covers_what_was_read()
    {
        var signs = PdfText.ReadSigns(Write([At("Facture", 0.25, 0.5, 0.2, 0.02)]));
        AssertNear(0.25 * 595, signs[0].Left);
        AssertNear(0.45 * 595, signs[6].Right);
        AssertNear(0.48 * 842, signs[0].Top);
        AssertNear(0.50 * 842, signs[0].Bottom);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_turned_and_cropped_page_keeps_its_words_in_place(int turns)
    {
        using var source = Fixture.Open(Write([]));
        var page = new KeptPage(new(source, 0, turns, new(0.1, 0.2, 0.7, 0.6))) { Words = [At("Facture", 0.25, 0.5, 0.2, 0.02)] };
        var file = WriteAll([page]);
        using var copy = Fixture.Open(file);
        var size = copy.GetPageSize(0);
        var signs = PdfText.ReadSigns(file);
        Assert.Equal("Facture", string.Concat(signs.Take(7).Select(s => s.Character)));
        AssertNear(0.25 * size.Width, signs[0].Left);
        AssertNear(0.45 * size.Width, signs[6].Right);
        AssertNear(0.50 * size.Height, signs[0].Bottom);
    }

    [Fact]
    public void Each_page_keeps_its_own_words_whatever_the_order()
    {
        using var source = Fixture.Open(Write([]));
        var picture = new PicturePage(Sheet, Fixture.Read(Picture));
        var file = WriteAll([
            picture with { Words = [At("one", 0.1, 0.1)] },
            new KeptPage(new(source, 0)) { Words = [At("two", 0.1, 0.1)] },
            picture,
            picture with { Words = [At("four", 0.1, 0.1)] },
        ]);
        Assert.Equal(["one", "two", "", "four"], Enumerable.Range(0, 4).Select(i => PdfText.Read(file, i).Trim()));
    }

    [Fact]
    public void Nothing_more_is_seen_on_the_page()
    {
        PageWord[] words = [At("Facture", 0.1, 0.5, 0.8, 0.4)];
        using var plain = Fixture.Open(Write([]));
        using var searchable = Fixture.Open(Write(words));
        AssertLooksTheSame(plain, searchable);
    }

    [Fact]
    public void A_word_flattened_or_empty_is_left_out()
    {
        var file = Write([At("", 0.1, 0.1), At("flat", 0.1, 0.1, 0, 0.02), At("line", 0.1, 0.1, 0.1, 0), At("kept", 0.1, 0.3)]);
        Assert.Equal(["kept"], Lines(file));
    }

    [Fact]
    public void Words_weigh_little()
    {
        PageWord[] words = [.. Enumerable.Range(0, 500).Select(i => At("mot" + i, 0.05 + 0.09 * (i % 10), 0.05 + 0.018 * (i / 10)))];
        Assert.InRange(Write(words).Length - Write([]).Length, 1, 60_000);
    }

    private const string Picture = "exif-1.jpg";

    private static void AssertLooksTheSame(IOpenDocument expected, IOpenDocument actual) =>
        Tools.Sheet.AssertSame(expected.Draw(0, 72), actual.Draw(0, 72));

    private static PageWord At(string text, double left, double foot, double width = 0.08, double height = 0.02, bool isFollowedBySpace = true) =>
        new(text, new(left, foot), new(left + width, foot), new(left, foot - height), isFollowedBySpace);

    private static byte[] Write(PageWord[] words) => WriteAll([new PicturePage(Sheet, Fixture.Read(Picture)) { Words = words }]);

    private static byte[] WriteAll(IReadOnlyList<PdfPage> pages)
    {
        using var output = new MemoryStream();
        PdfWriter.Write(pages, output, TestContext.Current.CancellationToken);
        return output.ToArray();
    }

    private static string[] Lines(byte[] file) =>
        PdfText.Read(file).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static void AssertNear(double expected, double actual) => Assert.InRange(actual, expected - 0.6, expected + 0.6);
}
