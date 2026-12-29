using PrinterApp.Editing.Inspection;
using PrinterApp.Editing.Pages;
using PrinterApp.Editing.Tests.Tools;

namespace PrinterApp.Editing.Tests;

public sealed class InspectionTests : EditingTest
{
    [Theory]
    [InlineData(1.0, 0)]
    [InlineData(-2.4, 0)]
    [InlineData(7.3, 0)]
    [InlineData(-9, 0)]
    [InlineData(3.2, 1)]
    [InlineData(-1.7, 3)]
    public void A_page_of_text_laid_askew_is_straightened(double slant, int turns)
    {
        var found = Inspect(new PaperSheet().Write(150, 160, 940, 38), slant, turns);
        Assert.Equal(-slant, found.Slant, 0.11);
        Assert.False(found.IsPicture);
        Assert.False(found.IsBlank);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.15)]
    public void A_page_that_looks_straight_is_left_alone(double slant) =>
        Assert.Equal(0, Inspect(new PaperSheet().Write(150, 160, 940, 38), slant).Slant);

    [Fact]
    public void A_few_lines_are_enough() =>
        Assert.Equal(-2, Inspect(new PaperSheet().Write(150, 160, 700, 3), 2).Slant, 0.2);

    [Fact]
    public void A_photo_on_the_glass_is_straightened_and_cut_out()
    {
        var found = Inspect(new PaperSheet().Fill(200, 300, 600, 900, 110, noise: 60), 4);
        Assert.Equal(-4, found.Slant, 0.11);
        Assert.True(found.IsPicture);
        AssertBox(new(200 / 1240.0, 300 / 1754.0, 600 / 1240.0, 900 / 1754.0), found.Content);
    }

    [Fact]
    public void A_picture_without_a_line_does_not_lean()
    {
        var sheet = new PaperSheet();
        for (var y = 0; y < 900; y++)
        {
            var half = (int)Math.Sqrt(450 * 450 - (y - 450) * (y - 450));
            if (half > 0) sheet.Fill(620 - half, 400 + y, 2 * half, 1, 110, noise: 60);
        }
        Assert.Equal(0, Inspect(sheet).Slant);
    }

    [Fact]
    public void A_photo_that_fills_the_page_is_left_alone() =>
        Assert.Equal(PageFindings.None, Inspect(new PaperSheet().Fill(0, 0, 1240, 1754, 120, noise: 100)));

    [Theory]
    [InlineData(200)]
    [InlineData(232)]
    public void The_light_sky_of_a_photo_that_fills_the_page_is_kept(byte sky)
    {
        var sheet = new PaperSheet().Fill(0, 0, 1240, 700, sky, noise: 3).Fill(0, 700, 1240, 1054, 110, noise: 60);
        Assert.False(Inspect(sheet).IsPicture);
    }

    [Theory]
    [InlineData(225)]
    [InlineData(237)]
    public void The_light_parts_of_a_photo_on_the_glass_are_kept(byte sky)
    {
        var found = Inspect(new PaperSheet().Fill(200, 300, 600, 250, sky, noise: 2).Fill(200, 550, 600, 650, 110, noise: 60));
        Assert.True(found.IsPicture);
        AssertBox(new(200 / 1240.0, 300 / 1754.0, 600 / 1240.0, 900 / 1754.0), found.Content, 0.008);
    }

    [Fact]
    public void A_stamp_a_thick_line_or_a_plain_box_is_no_photo()
    {
        Assert.False(Inspect(new PaperSheet().Fill(300, 300, 90, 60, 110, noise: 60)).IsPicture);
        Assert.False(Inspect(new PaperSheet().Fill(150, 300, 900, 20, 60)).IsPicture);
        Assert.False(Inspect(new PaperSheet().Fill(150, 300, 900, 600, 170, noise: 3).Write(200, 350, 700, 10)).IsPicture);
    }

    [Fact]
    public void A_line_at_the_very_foot_of_a_page_is_not_a_shadow() =>
        Assert.False(Inspect(new PaperSheet().Write(200, 1734, 600, 1)).IsBlank);

    [Fact]
    public void A_line_drawn_askew_does_not_turn_the_page()
    {
        var sheet = new PaperSheet();
        for (var x = 0; x < 900; x++) sheet.Fill(170 + x, 800 + (int)(x * Math.Tan(6 * Math.PI / 180)), 1, 5, 40);
        Assert.Equal(0, Inspect(sheet).Slant);
    }

    [Fact]
    public void A_card_that_straightening_would_push_off_the_page_is_left_askew()
    {
        var sheet = new PaperSheet();
        // Leans by 8 degrees clockwise, its corner against the top left of the glass.
        var (sin, cos) = (Math.Sin(8 * Math.PI / 180), Math.Cos(8 * Math.PI / 180));
        for (var y = 0; y < 400; y++)
            for (var x = 0; x < 560; x++)
            {
                var (dx, dy) = (x - 320 * sin, y);
                var (along, across) = (dx * cos + dy * sin, dy * cos - dx * sin);
                if (along is >= 0 and < 500 && across is >= 0 and < 320) sheet.Fill(x, y, 1, 1, 110, noise: 60);
            }
        Assert.Equal((0, false), (Inspect(sheet).Slant, Inspect(sheet).IsPicture));
    }

    [Fact]
    public void A_photo_is_still_whole_once_tidied()
    {
        using var document = new PaperSheet().Fill(200, 300, 600, 900, 110, noise: 60).Scan(Store());
        PageFindings found;
        using (var open = document.Open()) found = PageInspector.Inspect(open, 0, true, Token);
        document.Tidy(new Dictionary<int, PageFindings> { [document.Pages[0].Id] = found });
        using var tidied = document.Open();
        var size = tidied.GetPageSize(0);
        // Never less than the photo, and a hair more at most.
        Assert.InRange(size.Width, 600 * 72 / 150.0 - 0.5, 600 * 72 / 150.0 + 6);
        Assert.InRange(size.Height, 900 * 72 / 150.0 - 0.5, 900 * 72 / 150.0 + 6);
        Assert.Equal((0, null), (PageInspector.Inspect(tidied, 0, true, Token).Slant, PageInspector.Inspect(tidied, 0, true, Token).Content));
    }

    [Fact]
    public void A_short_letter_keeps_its_whole_page_but_tells_where_its_text_is()
    {
        var found = Inspect(new PaperSheet().Write(200, 200, 500, 6));
        Assert.False(found.IsPicture);
        AssertBox(new(171 / 1240.0, 163 / 1754.0, 556 / 1240.0, 260 / 1754.0), found.Content, 0.015);
    }

    [Fact]
    public void Dust_and_the_shadow_of_an_edge_leave_a_page_blank()
    {
        var sheet = new PaperSheet().Fill(0, 0, 10, 1754, 90).Fill(0, 1746, 1240, 8, 120);
        for (var i = 0; i < 40; i++) sheet.Fill(100 + 27 * i, 100 + 40 * i, 2, 2, 60);
        Assert.Equal(PageFindings.None with { IsBlank = true }, Inspect(sheet));
    }

    [Fact]
    public void What_shows_through_from_the_other_side_leaves_a_page_blank() =>
        Assert.True(Inspect(new PaperSheet().Write(150, 160, 940, 38, level: 225)).IsBlank);

    [Fact]
    public void A_page_number_or_light_pencil_is_not_blank()
    {
        Assert.False(Inspect(new PaperSheet().Fill(615, 1650, 3, 16, 40).Fill(610, 1650, 5, 3, 40)).IsBlank);
        Assert.False(Inspect(new PaperSheet().Write(150, 160, 300, 1, level: 190)).IsBlank);
    }

    [Fact]
    public void Yellowed_paper_is_paper() => Assert.True(Inspect(new PaperSheet(paper: 200)).IsBlank);

    [Theory]
    [InlineData(300)]
    [InlineData(1000)]
    public void A_sheet_that_stopped_moving_is_told_and_left_as_it_came(int line) =>
        Assert.Equal(PageFindings.None with { IsStuck = true }, Inspect(new PaperSheet().Write(150, 160, 940, 38).StopAt(line)));

    [Theory]
    [InlineData(2)]
    [InlineData(8)]
    [InlineData(20)]
    public void Empty_lines_at_the_end_do_not_hide_a_stopped_sheet(int lines) =>
        Assert.True(Inspect(new PaperSheet().Write(150, 160, 940, 38).StopAt(300).Fill(0, 1754 - lines, 1240, lines, 255)).IsStuck);

    [Fact]
    public void Nor_does_a_noisy_sensor() =>
        Assert.True(Inspect(new PaperSheet().Write(150, 160, 940, 38).StopAt(300, noise: 10)).IsStuck);

    [Fact]
    public void Neither_a_table_nor_dust_on_the_reading_glass_is_a_stopped_sheet()
    {
        var table = new PaperSheet().Write(150, 160, 940, 6);
        for (var i = 0; i < 9; i++) table.Fill(120 + 120 * i, 400, 3, 1354, 40);
        Assert.False(Inspect(table).IsStuck);
        var ruled = new PaperSheet();
        for (var i = 0; i < 28; i++) ruled.Fill(60 + 40 * i, 0, 2, 1754, 120);
        Assert.False(Inspect(ruled.Write(150, 160, 940, 20)).IsStuck);
        Assert.False(Inspect(ruled, slant: 0.4).IsStuck);
        var streaks = new PaperSheet();
        for (var i = 0; i < 20; i++) streaks.Fill(60 + 55 * i, 0, 3, 1754, 90);
        Assert.False(Inspect(streaks).IsStuck);
        Assert.False(Inspect(streaks.Write(150, 160, 940, 20)).IsStuck);
    }

    [Fact]
    public void Text_down_to_the_foot_is_not_a_stopped_sheet() =>
        Assert.False(Inspect(new PaperSheet().Write(150, 160, 940, 44)).IsStuck);

    [Theory]
    [InlineData(40)]
    [InlineData(190)]
    public void A_foot_line_cut_by_the_end_of_the_page_is_not_a_stopped_sheet(byte level)
    {
        var sheet = new PaperSheet().Write(150, 160, 940, 20);
        for (var i = 0; i < 20; i++) sheet.Fill(200 + 15 * i, 1744, 6, 10, level);
        Assert.False(Inspect(sheet).IsStuck);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void A_sheet_that_stopped_on_bare_paper_is_told_too(int noise) =>
        Assert.True(Inspect(new PaperSheet().Write(150, 160, 940, 2).StopAt(260, noise)).IsStuck);

    [Theory]
    [InlineData(246)]
    [InlineData(255)]
    public void A_short_letter_is_not_a_stopped_sheet(byte paper) =>
        Assert.False(Inspect(new PaperSheet(paper).Write(150, 160, 940, 6)).IsStuck);

    [Fact]
    public void Nor_is_a_short_letter_that_the_scanner_whitened_behind_a_dirty_glass()
    {
        var sheet = new PaperSheet().Fill(0, 0, 1240, 1754, 255);
        for (var x = 0; x < 1240; x += 4) sheet.Fill(x, 0, 2, 1754, 251);
        Assert.False(Inspect(sheet.Write(150, 160, 940, 6)).IsStuck);
    }

    /// <summary>Past its foot, some scanners read their own backing, which does not move.</summary>
    [Theory]
    [InlineData(252)]
    [InlineData(238)]
    public void A_sheet_shorter_than_the_page_is_not_a_stopped_sheet(byte backing) =>
        Assert.False(Inspect(new PaperSheet().Write(150, 160, 940, 6).Fill(0, 874, 1240, 1, backing, 3).StopAt(874, 0)).IsStuck);

    [Fact]
    public void On_the_glass_no_sheet_can_stop() =>
        Assert.False(Inspect(new PaperSheet().Write(150, 160, 940, 38).StopAt(300), isFromFeeder: false).IsStuck);

    [Fact]
    public void Pages_are_tidied_in_one_step_to_undo_except_those_already_changed()
    {
        using var document = Scan(3);
        document.Turn(Set(2), 1);
        var before = document.Pages;
        var box = new CropBox(0.1, 0.1, 0.5, 0.5);
        document.Tidy(new Dictionary<int, PageFindings>
        {
            [1] = new(1.5, box, IsPicture: true, IsBlank: false),
            [2] = new(1.5, box, IsPicture: true, IsBlank: false),
            [3] = new(-2, box, IsPicture: false, IsBlank: false),
            [9] = new(-2, null, IsPicture: false, IsBlank: false),
        });
        Assert.Equal([new() { Slant = 1.5, Crop = box }, new() { Turns = 1 }, new() { Slant = -2 }], document.Pages.Select(p => p.Geometry));
        Assert.Equal(EditKind.Tidy, document.NextUndo);
        document.Undo();
        Assert.Equal(before, document.Pages);
    }

    [Fact]
    public void Looking_changes_nothing_to_undo()
    {
        using var document = Scan(1);
        document.Tidy(new Dictionary<int, PageFindings> { [1] = PageFindings.None });
        Assert.Equal(EditKind.Add, document.NextUndo);
    }

    private PageFindings Inspect(PaperSheet sheet, double slant = 0, int turns = 0, bool isFromFeeder = true)
    {
        using var document = sheet.Scan(Store(), slant, turns);
        using var open = document.Open();
        return PageInspector.Inspect(open, 0, isFromFeeder, Token);
    }

    private static void AssertBox(CropBox expected, CropBox? actual, double tolerance = 0.006)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.Left, actual.Left, tolerance);
        Assert.Equal(expected.Top, actual.Top, tolerance);
        Assert.Equal(expected.Width, actual.Width, tolerance);
        Assert.Equal(expected.Height, actual.Height, tolerance);
    }
}
