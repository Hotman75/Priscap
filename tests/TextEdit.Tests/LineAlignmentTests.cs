using PrinterApp.Imaging;
using PrinterApp.TextEdit.Tests.Tools;
using SkiaSharp;

namespace PrinterApp.TextEdit.Tests;

/// <summary>A title stays centered, and a date stays against its margin, when a word gets longer or goes away.</summary>
public sealed class LineAlignmentTests
{
    private const string Title = "Report of the May meeting", Date = "Lyon, 12 May 2026";

    [Theory]
    [InlineData("May", "September", 0)]
    [InlineData("Report", "Minutes", 0)]
    [InlineData("meeting", "", 0)]
    [InlineData("May", "September", 0.012)]
    public void A_centered_title_stays_centered(string word, string text, double lean) =>
        Check($"title-{word}-{lean}", word, text, lean, (sheet, title) => Letter(sheet, title, Date), Title);

    [Theory]
    [InlineData("May", "September", 0)]
    [InlineData("Lyon,", "Marseille,", 0)]
    [InlineData("2026", "", 0)]
    [InlineData("May", "September", -0.02)]
    public void A_date_stays_against_the_right_margin(string word, string text, double lean) =>
        Check($"date-{word}-{lean}", word, text, lean, (sheet, date) => Letter(sheet, "Report of the meeting", date), Date);

    [Fact]
    public void A_price_stays_under_the_others() =>
        Check("price", "29.90", "1,129.90", 0, (sheet, price) =>
        {
            foreach (var (name, amount, y) in new[] { ("Cost", "Amount", 100), ("Seeds", "48.00", 170), ("Glass", "65.50", 240), ("Paint", price, 310) })
            {
                sheet.Write(name, 120, y);
                sheet.WriteAt(1, amount, 1500, y);
            }
        }, "29.90");

    [Fact]
    public void A_price_as_wide_as_the_others_stays_under_them() =>
        Check("amounts", "29.90", "1,129.90", 0, (sheet, price) =>
        {
            foreach (var (name, amount, y) in new[] { ("Seeds", "48.00", 100), ("Glass", "65.50", 170), ("Paint", price, 240) })
            {
                sheet.Write(name, 120, y);
                sheet.WriteAt(1, amount, 1500, y);
            }
        }, "29.90");

    [Fact]
    public void Dots_that_lead_to_a_price_keep_the_name_in_place() =>
        Check("dots", "48.00", "1,148.00", 0, (sheet, line) =>
        {
            sheet.Write(line, 120, 100);
            sheet.WriteAt(1, "65.50", 120 + Length("Seeds .................... 48.00"), 170);
            sheet.WriteAt(1, "Total 113.50", 120 + Length("Seeds .................... 48.00"), 240);
        }, "Seeds .................... 48.00", unread: "....................");

    [Fact]
    public void A_line_with_a_word_that_was_not_read_keeps_its_start() =>
        Check("unread", "hall", "room", 0, (sheet, line) =>
        {
            sheet.Write(line, 200, 100);
            sheet.WriteAt(1, "Its members gave their view of the works that are planned", Ends, 170);
            sheet.WriteAt(1, "Nobody asked for more time before the end of the evening", Ends, 240);
        }, "The yearly meeting was held in the large hall yesterday", unread: "meeting");

    [Fact]
    public void The_lines_of_an_address_keep_their_start() =>
        Check("address", "Garden", "Gardening", 0, (sheet, line) =>
        {
            sheet.Write("Mill Street", 900, 100);
            sheet.Write(line, 900, 170);
            // Two lines of the letter happen to end under the address.
            sheet.WriteAt(1, "The yearly meeting was held in the hall", 900 + Length("The Garden club"), 310);
            sheet.WriteAt(1, "The budget pays for the seeds", 900 + Length("The Garden club"), 380);
        }, "The Garden club");

    [Fact]
    public void The_lines_of_a_paragraph_keep_their_start() =>
        Check("paragraph", "bureau", "committee", 0, (sheet, line) =>
        {
            sheet.Write("The yearly meeting was held in the large hall of the town", 120, 100);
            sheet.Write(line, 120, 170);
            sheet.Write("then answered the questions of all those present", 120, 240);
        }, "The bureau showed the work of the year");

    [Fact]
    public void The_first_line_of_a_justified_paragraph_keeps_its_start() =>
        Check("indent", "hall", "room", 0, (sheet, line) =>
        {
            // The lines below end where the first one did before it was corrected.
            sheet.Write(line, 200, 100);
            sheet.WriteAt(1, "Its members gave their view of the works that are planned", Ends, 170);
            sheet.WriteAt(1, "Nobody asked for more time before the end of the evening", Ends, 240);
        }, "The yearly meeting was held in the large hall yesterday");

    [Fact]
    public void A_title_that_meets_what_stands_before_it_is_told()
    {
        using var sheet = new Paper();
        sheet.Write("Garden club of the town", 120, 100);
        sheet.WriteAt(1, "12 May", 760, 100);
        sheet.WriteAt(1, "Amount", 760, 170);
        sheet.WriteAt(1, "48.00", 760, 240);
        var page = sheet.Scan();
        var at = sheet.Words.FindIndex(w => w.Text == "May");

        Assert.True(TextCorrector.Correct(page, sheet.Words, at, "Mai", null, TestContext.Current.CancellationToken)!.Fits);
        Assert.False(TextCorrector.Correct(page, sheet.Words, at, "September", null, TestContext.Current.CancellationToken)!.Fits);
    }

    private static readonly float Ends = 200 + Length("The yearly meeting was held in the large hall yesterday");

    private static float Length(string text)
    {
        using var face = SKFontManager.Default.MatchFamily("Arial", SKFontStyle.Normal);
        using var font = new SKFont(face, 46) { Subpixel = true, LinearMetrics = true, Hinting = SKFontHinting.None };
        return font.MeasureText(text);
    }

    private static void Letter(Paper sheet, string title, string date)
    {
        sheet.Write("Garden club", 120, 100);
        sheet.WriteAt(1, date, 1580, 100);
        sheet.WriteAt(0.5, title, 850, 200, 64, SKFontStyle.Bold);
        sheet.Write("The yearly meeting was held in the hall of the town with members.", 120, 300);
        sheet.Write("The budget is balanced, and pays for the seeds.", 120, 370);
        sheet.WriteAt(1, "The secretary", 1580, 470);
    }

    /// <summary>Corrects a word of a line, and compares with the sheet typed so from the start.</summary>
    private static void Check(string name, string word, string text, double lean, Action<Paper, string> type, string line, string? unread = null)
    {
        using var before = new Paper(height: 560, lean: lean);
        using var after = new Paper(height: 560, lean: lean);
        type(before, line);
        type(after, (text.Length == 0 ? line.Replace(word, "").Replace("  ", " ") : line.Replace(word, text)).Trim());
        var (page, wanted) = (before.Scan(), after.Scan());
        var words = line.Split(' ');
        var first = before.Words.Select((w, i) => i).First(i => before.Words.Skip(i).Take(words.Length).Select(w => w.Text).SequenceEqual(words));

        var target = before.Words[first + Array.IndexOf(words, word)];
        var baseline = (int)(before.Words[first].Start.Y * page.Height);
        var read = before.Words.Where(w => w.Text != unread).ToList();

        var correction = TextCorrector.Correct(page, read, read.IndexOf(target), text, null, TestContext.Current.CancellationToken);

        Assert.NotNull(correction);
        var seen = correction.Apply(page);
        Compare.Show($"side-{name}", page, seen, wanted);
        TestContext.Current.TestOutputHelper?.WriteLine($"{Compare.Apart(seen, wanted):0.000}, {Compare.Apart(page, wanted):0.000} before, {correction.Family}");
        Assert.True(correction.Fits);
        Assert.InRange(Compare.Apart(seen, wanted), 0, 0.12);
        // The rows of a page laid askew cross its lines.
        if (lean != 0) return;
        var (edges, typed) = (Edges(seen, baseline), Edges(wanted, baseline));
        Assert.Equal(typed.Count, edges.Count);
        Assert.All(typed.Zip(edges), pair => Assert.InRange(pair.Second - pair.First, -3, 3));
    }

    /// <summary>Where the ink of a line starts and stops, wide gaps apart.</summary>
    private static List<int> Edges(PixelImage page, int baseline)
    {
        var inked = Enumerable.Range(0, page.Width).Where(x => Enumerable.Range(baseline - 30, 28).Any(y => page.Line(y)[3 * x] < 128)).ToList();
        return [inked[0], .. inked.Zip(inked.Skip(1)).Where(p => p.Second - p.First > 60).SelectMany(p => new[] { p.First, p.Second }), inked[^1]];
    }
}
