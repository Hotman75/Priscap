using PrinterApp.Documents;
using PrinterApp.Export.Tests.Tools;
using PrinterApp.Export.Texts;

namespace PrinterApp.Export.Tests;

public sealed class TextLayoutTests
{
    // About 260 points wide in a size of 11.
    private const string Long = "Thank you for giving us your trust. The typed";

    private static TextPage Lay(Typed typed) => TextLayout.Of(typed.Words, Typed.Page);

    private static string[] Texts(TextPage page) => [.. page.Paragraphs.Select(p => string.Join('|', p.Parts.Select(x => x.Text)))];

    [Fact]
    public void Lines_that_follow_each_other_make_one_paragraph()
    {
        var page = Lay(new Typed().Line(Long, 70, 100).Line(Long, 70, 114).Line("pages end.", 70, 128).Line(Long, 70, 156).Line("It ends.", 70, 170));

        Assert.Equal([$"{Long} {Long} pages end.", $"{Long} It ends."], Texts(page));
        Assert.All(page.Paragraphs, p => Assert.Equal((11.0, 0.0, 0.0, TextSide.Start), (p.Size, p.Indent, p.FirstIndent, p.Side)));
        Assert.Equal(14, page.Paragraphs[1].Before, 0.5);
        Assert.Equal((70.0, 88.0), (Math.Round(page.Lead), Math.Round(page.Top)));
    }

    [Fact]
    public void A_line_that_stops_early_ends_its_paragraph()
    {
        var page = Lay(new Typed().Line(Long, 70, 100).Line("Paul Martin", 70, 114).Line("12 Mill Road", 70, 128).Line("London", 70, 142));

        Assert.Equal([$"{Long} Paul Martin", "12 Mill Road", "London"], Texts(page));
    }

    [Fact]
    public void A_row_keeps_its_cells_at_their_places()
    {
        var page = Lay(new Typed().Line("Paper", 70, 100).Line("4.50", 400, 100).Line("Ink", 70, 114).Line("19.00", 400, 114));

        Assert.Equal(["Paper|4.50", "Ink|19.00"], Texts(page));
        Assert.All(page.Paragraphs, p => Assert.Equal(400, p.Parts[1].At, 0.5));
    }

    [Fact]
    public void A_table_read_one_column_after_the_other_gets_its_rows_back()
    {
        var page = Lay(new Typed().Line("Our costs", 70, 60).Line("Item", 70, 100).Line("Seeds", 70, 118).Line("Paint", 70, 154)
            .Line("Count", 300, 101).Line("12", 300, 119).Line("7", 300, 137).Line("1", 300, 155)
            .Line("Price", 480, 102).Line("48.00", 480, 120).Line("65.50", 480, 138).Line("29.90", 480, 156).Line("Thank you", 70, 220));

        Assert.Equal(["Our costs", "Item|Count|Price", "Seeds|12|48.00", "7|65.50", "Paint|1|29.90", "Thank you"], Texts(page));
    }

    [Fact]
    public void Two_columns_of_text_are_read_one_after_the_other()
    {
        const string Narrow = "Thank you for giving us your trust";
        var page = Lay(new Typed().Line(Narrow, 60, 100).Line(Narrow, 60, 114).Line("Left.", 60, 128)
            .Line(Narrow, 320, 100).Line(Narrow, 320, 114).Line("Right.", 320, 128));

        Assert.Equal([$"{Narrow} {Narrow} Left.", $"{Narrow} {Narrow} Right."], Texts(page));
    }

    [Fact]
    public void Short_paragraphs_side_by_side_are_not_the_rows_of_a_table()
    {
        const string Narrow = "Thank you for giving us your trust";
        var typed = new Typed();
        foreach (var (left, end) in new[] { (60, "Left."), (320, "Right.") })
            for (var i = 0; i < 4; i++) typed.Line(Narrow, left, 100 + i * 28).Line(end, left, 114 + i * 28);

        Assert.Equal([.. Enumerable.Repeat($"{Narrow} Left.", 4), .. Enumerable.Repeat($"{Narrow} Right.", 4)], Texts(Lay(typed)));
    }

    [Fact]
    public void Long_names_keep_their_prices()
    {
        var page = Lay(new Typed().Line("Repair of the pump in the garden", 70, 100).Line("Two new windows for the greenhouse door", 70, 118).Line("Paint", 70, 136)
            .Line("48.00", 480, 100).Line("65.50", 480, 118).Line("29.90", 480, 136));

        Assert.Equal(["Repair of the pump in the garden|48.00", "Two new windows for the greenhouse door|65.50", "Paint|29.90"], Texts(page));
    }

    [Fact]
    public void Many_numbers_do_not_turn_a_Hebrew_page_around()
    {
        var typed = new Typed().LineFromRight("שלום עולם", 520, 100);
        for (var i = 0; i < 6; i++) typed.LineFromRight("48.00", 200, 130 + i * 18);

        var page = Lay(typed);

        Assert.True(page.IsRightToLeft);
        Assert.Equal("שלום עולם", Texts(page)[0]);
    }

    [Fact]
    public void Lines_of_Korean_keep_the_space_between_their_words()
    {
        Assert.Equal(" ", TextLines.Between("안녕", "세계"));
        Assert.Equal("", TextLines.Between("日本", "東京"));
    }

    [Fact]
    public void Room_is_left_after_the_widest_line_without_moving_the_others()
    {
        var page = Lay(new Typed().Line("Report", 205, 80, 20).Line(Long + " and more words here", 70, 120).Line("Paul", 383, 160));

        var (title, signature) = (page.Paragraphs[0], page.Paragraphs[^1]);
        Assert.True(page.Trail >= 18 && signature.EndIndent > 20);
        Assert.Equal((TextSide.Center, TextSide.End), (title.Side, signature.Side));
        Assert.Equal(title.EndIndent, signature.EndIndent);
    }

    [Fact]
    public void A_title_keeps_its_size_and_its_middle()
    {
        var page = Lay(new Typed().Line("Report", 205, 80, 20).Line(Long + " and more words here", 70, 120).Line(Long + " and more words here", 70, 134));

        Assert.Equal((20.0, TextSide.Center), (page.Paragraphs[0].Size, page.Paragraphs[0].Side));
        Assert.Equal(2, page.Paragraphs.Count);
    }

    [Fact]
    public void Each_item_of_a_list_stays_apart()
    {
        var page = Lay(new Typed().Line($"1. {Long}", 70, 100).Line($"2. {Long}", 70, 114).Line($"- {Long}", 70, 128));

        Assert.Equal(3, page.Paragraphs.Count);
    }

    [Fact]
    public void The_first_line_of_a_paragraph_may_stand_apart()
    {
        var page = Lay(new Typed().Line(Long, 90, 100).Line(Long, 70, 114).Line(Long, 90, 128).Line(Long, 70, 142));

        Assert.Equal([$"{Long} {Long}", $"{Long} {Long}"], Texts(page));
        Assert.All(page.Paragraphs, p => Assert.Equal((0.0, 20.0), (p.Indent, Math.Round(p.FirstIndent))));
    }

    [Fact]
    public void Two_columns_are_read_one_after_the_other()
    {
        var page = Lay(new Typed().Line(Long, 40, 100).Line("ends here.", 40, 114).Line(Long, 320, 100).Line("ends there.", 320, 114));

        Assert.Equal([$"{Long} ends here.", $"{Long} ends there."], Texts(page));
    }

    [Fact]
    public void A_word_cut_at_the_end_of_a_line_is_put_together()
    {
        var page = Lay(new Typed().Line(Long + " informa-", 70, 100).Line("tion ends.", 70, 114));

        Assert.Equal([Long + " informa-tion ends."], Texts(page));
    }

    [Fact]
    public void Text_from_right_to_left_starts_on_the_right()
    {
        var page = Lay(new Typed().LineFromRight("שלום לכולם וברוכים הבאים", 525, 100).LineFromRight("מחיר", 525, 140).LineFromRight("כאן", 200, 140));

        Assert.True(page.IsRightToLeft);
        Assert.Equal(["שלום לכולם וברוכים הבאים", "מחיר|כאן"], Texts(page));
        Assert.Equal((70.0, 395.0), (Math.Round(page.Lead), Math.Round(page.Paragraphs[1].Parts[1].At)));
    }

    [Fact]
    public void Signs_without_spaces_are_not_given_any()
    {
        PageWord Sign(string text, double x, double y) => new(text, new(x, y), new(x + 0.02, y), new(x, y - 0.014), false);

        var page = TextLayout.Of([Sign("東", 0.1, 0.1), Sign("京", 0.12, 0.1), Sign("都", 0.1, 0.12)], Typed.Page);

        Assert.Equal(["東京都"], Texts(page));
    }

    [Theory]
    [InlineData("nous", 0.52), InlineData("Le", 0.72), InlineData("pas", 0.73), InlineData("Page", 0.93), InlineData("été", 0.72)]
    public void Lines_without_tall_letters_are_as_large_as_the_others(string text, double height) => Assert.Equal(11, LetterSize.Of(text, height * 11).Size, 0.5);

    [Fact]
    public void An_empty_page_and_a_very_large_one_stay_possible()
    {
        Assert.Empty(TextLayout.Of([], Typed.Page).Paragraphs);
        var large = TextLayout.Of(new Typed().Line("Plan", 70, 100).Words, new(3370, 2384));
        Assert.Equal(1584, large.Width, 0.01);
    }
}
