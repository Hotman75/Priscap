using System.Diagnostics;
using PrinterApp.Imaging;
using PrinterApp.TextEdit.Tests.Tools;
using SkiaSharp;

namespace PrinterApp.TextEdit.Tests;

public sealed class TextCorrectorTests
{
    private const string Before = "The meeting with Paul Martin is on Monday morning", After = "The meeting with Paul Bernardin is on Monday morning";
    private const int Martin = 4;

    [Theory]
    [InlineData("Arial", 46)]
    [InlineData("Times New Roman", 50)]
    [InlineData("Georgia", 42)]
    [InlineData("Verdana", 40)]
    [InlineData("Courier New", 46)]
    [InlineData("Segoe UI", 46)]
    [InlineData("Arial", 28)]
    public void A_word_is_written_again_as_if_the_line_had_been_typed_so(string family, int size)
    {
        var (page, words) = Line(Before, family, size);
        var (wanted, _) = Line(After, family, size);

        var clock = Stopwatch.StartNew();
        var correction = Correct(page, words, Martin, "Bernardin");
        TestContext.Current.TestOutputHelper?.WriteLine($"{clock.ElapsedMilliseconds} ms, {correction.Family}");

        var after = correction.Apply(page);
        Compare.Show($"{family}-{size}", page, after, wanted);
        Assert.True(correction.Fits);
        Assert.Contains(family, correction.Families.Take(3));
        Assert.InRange(Compare.Apart(after, wanted), 0, 0.35);
    }

    [Theory]
    [InlineData(700, 0)]
    [InlineData(400, 2)]
    public void Bold_and_italic_are_kept(int weight, int slant)
    {
        var style = new SKFontStyle(weight, 5, (SKFontStyleSlant)slant);
        var (page, words) = Line(Before, "Arial", 46, style);
        var (wanted, _) = Line(After, "Arial", 46, style);

        var after = Correct(page, words, Martin, "Bernardin", "Arial").Apply(page);

        Compare.Show($"style-{weight}-{slant}", page, after, wanted);
        Assert.InRange(Compare.Apart(after, wanted), 0, 0.35);
    }

    [Theory]
    [InlineData(0xFFF6E7B4, 0xFF1E3A8A)]
    [InlineData(0xFF1F2937, 0xFFFFFFFF)]
    public void The_colors_of_the_paper_and_of_the_ink_are_kept(uint paper, uint ink)
    {
        using var sheet = new Paper(color: new SKColor(paper));
        sheet.Write(Before, 120, 200, color: new SKColor(ink));
        using var typed = new Paper(color: new SKColor(paper));
        typed.Write(After, 120, 200, color: new SKColor(ink));
        var (page, wanted) = (sheet.Scan(), typed.Scan());

        var after = Correct(page, sheet.Words, Martin, "Bernardin").Apply(page);

        Compare.Show($"color-{paper:X}", page, after, wanted);
        Assert.InRange(Compare.Apart(after, wanted), 0, 0.35);
    }

    [Theory]
    [InlineData(0.012)]
    [InlineData(-0.02)]
    public void A_page_laid_askew_keeps_its_slope(double lean)
    {
        using var sheet = new Paper(lean: lean);
        using var typed = new Paper(lean: lean);
        sheet.Write(Before, 120, 200);
        typed.Write(After, 120, 200);
        var (page, wanted) = (sheet.Scan(), typed.Scan());

        var after = Correct(page, sheet.Words, Martin, "Bernardin").Apply(page);

        Compare.Show($"lean-{lean}", page, after, wanted);
        Assert.InRange(Compare.Apart(after, wanted), 0, 0.45);
    }

    [Fact]
    public void The_next_column_and_the_other_lines_do_not_move()
    {
        using var sheet = new Paper();
        sheet.Write("A line above, with its own words", 120, 130);
        sheet.Write("Total for June", 120, 200);
        sheet.Write("420.00", 1300, 200);
        sheet.Write("A line below, with its own words", 120, 270);
        var page = sheet.Scan();
        var index = sheet.Words.FindIndex(w => w.Text == "June");

        var correction = Correct(page, sheet.Words, index, "September");
        var after = correction.Apply(page);

        Compare.Show("columns", page, after);
        Assert.True(correction.Fits);
        Assert.Equal(0, Compare.Apart(after, page, 1200));
        for (var y = 0; y < 145; y++) Assert.True(page.Line(y).SequenceEqual(after.Line(y)), $"row {y}");
        for (var y = 236; y < page.Height; y++) Assert.True(page.Line(y).SequenceEqual(after.Line(y)), $"row {y}");
    }

    [Fact]
    public void A_word_too_long_for_its_cell_is_told_and_the_frame_stays()
    {
        using var sheet = new Paper();
        sheet.Rule(400, 100, 400, 300);
        sheet.Write("Paul Martin", 120, 200);
        sheet.Write("Paris", 430, 200);
        var page = sheet.Scan();

        Assert.True(Correct(page, sheet.Words, 1, "Morin").Fits);
        var tooLong = Correct(page, sheet.Words, 1, "Vandenberghe");

        Compare.Show("cell", page, tooLong.Apply(page));
        Assert.False(tooLong.Fits);
    }

    [Fact]
    public void A_line_longer_than_the_page_is_told()
    {
        var (page, words) = Line(Before + " at nine in the old", "Arial", 46);

        Assert.False(Correct(page, words, Martin, "Vandenberghe-Desrousseaux").Fits);
    }

    [Fact]
    public void A_word_taken_away_closes_the_line()
    {
        var (page, words) = Line(Before, "Arial", 46);
        var (wanted, _) = Line("The meeting with Paul is on Monday morning", "Arial", 46);

        var after = Correct(page, words, Martin, "").Apply(page);

        Compare.Show("away", page, after, wanted);
        Assert.InRange(Compare.Apart(after, wanted), 0, 0.6);
    }

    [Fact]
    public void The_same_word_changes_almost_nothing()
    {
        var (page, words) = Line(Before, "Times New Roman", 50);

        Assert.InRange(Compare.Apart(Correct(page, words, Martin, "Martin").Apply(page), page), 0, 0.05);
    }

    [Fact]
    public void A_word_is_no_darker_than_uneven_ink()
    {
        using var sheet = new Paper();
        sheet.Write(Before, 120, 200, "Times New Roman", 90, new SKFontStyle(700, 5, SKFontStyleSlant.Upright), new SKColor(75, 75, 75));
        var page = sheet.Scan();
        // Ink on plain paper is darker in small spots.
        var random = new Random(3);
        var spots = new int[page.Height / 4 + 1, page.Width / 4 + 1];
        for (var y = 0; y < spots.GetLength(0); y++) for (var x = 0; x < spots.GetLength(1); x++) spots[y, x] = random.Next(-40, 41);
        for (var y = 0; y < page.Height; y++)
        {
            var line = page.Line(y);
            for (var x = 0; x < page.Width; x++)
            {
                var inked = (255 - line[3 * x]) / 180.0;
                for (var i = 0; i < 3; i++) line[3 * x + i] = (byte)Math.Clamp(line[3 * x + i] + spots[y / 4, x / 4] * inked, 0, 255);
            }
        }

        var correction = Correct(page, sheet.Words, Martin, "Martin");

        var after = correction.Apply(page);
        Compare.Show("uneven", page, after);
        var (was, now) = (Compare.Ink(page, correction.Place), Compare.Ink(after, correction.Place));
        TestContext.Current.TestOutputHelper?.WriteLine($"{was} then {now}");
        Assert.InRange(now - was, -8, 8);
    }

    [Fact]
    public void A_font_can_be_chosen()
    {
        var (page, words) = Line(Before, "Arial", 46);

        Assert.Equal("Georgia", Correct(page, words, Martin, "Bernardin", "Georgia").Family);
        Assert.Null(TextCorrector.Correct(page, words, Martin, "Bernardin", "No such font", TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Joined_letters_and_empty_paper_are_refused()
    {
        var (page, words) = Line(Before, "Arial", 46);
        using var sheet = new Paper();
        var blank = sheet.Scan();

        Assert.Null(TextCorrector.Correct(page, words, Martin, "مرحبا", cancellation: TestContext.Current.CancellationToken));
        Assert.Null(TextCorrector.Correct(blank, words, Martin, "Bernardin", cancellation: TestContext.Current.CancellationToken));
    }

    [Fact]
    public void A_gray_page_stays_gray()
    {
        var (color, words) = Line(Before, "Arial", 46);
        var page = PixelImage.Create(color.Width, color.Height, PixelFormat.Gray8);
        for (var y = 0; y < page.Height; y++) for (var x = 0; x < page.Width; x++) page.Line(y)[x] = color.Line(y)[3 * x + 1];

        Assert.Equal(PixelFormat.Gray8, Correct(page, words, Martin, "Bernardin").Picture.Format);
    }

    private static (PixelImage Page, List<PrinterApp.Documents.PageWord> Words) Line(string text, string family, int size, SKFontStyle? style = null)
    {
        using var paper = new Paper();
        paper.Write(text, 120, 200, family, size, style);
        return (paper.Scan(), paper.Words);
    }

    private static TextCorrection Correct(PixelImage page, IReadOnlyList<PrinterApp.Documents.PageWord> words, int index, string text, string? family = null)
    {
        var correction = TextCorrector.Correct(page, words, index, text, family, TestContext.Current.CancellationToken);
        Assert.NotNull(correction);
        return correction;
    }
}
