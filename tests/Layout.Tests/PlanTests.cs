using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Imaging;

namespace PrinterApp.Layout.Tests;

public class PlanTests
{
    private static readonly SheetFormat A4 = SheetFormat.FromHundredthsOfMillimeter(21000, 29700, 300, 300, 300, 1200);
    private static readonly SheetFormat Edgeless = A4 with { Unprintable = Margins.None };

    [Fact]
    public void The_sheet_has_the_pixels_a_real_printer_accepts()
    {
        Assert.Equal((2480, 3507), A4.PixelsAt(300));
        Assert.Equal((2550, 3300), SheetFormat.FromHundredthsOfMillimeter(21590, 27940).PixelsAt(300));
    }

    [Theory]
    [InlineData(PageScaling.Fit)]
    [InlineData(PageScaling.ShrinkToFit)]
    public void A_page_that_fits_loses_nothing_and_is_centered(PageScaling scaling)
    {
        var placed = One(new(595.276, 841.89), new() { Sheet = A4, Scaling = scaling });
        var printable = placed.Visible;
        Assert.True(placed.Covers.Left >= printable.Left - 0.01 && placed.Covers.Right <= printable.Right + 0.01);
        Assert.Equal(printable.Top, placed.Covers.Top, 0.01);
        Assert.Equal(printable.Bottom, placed.Covers.Bottom, 0.01);
        Assert.Equal(printable.Left + printable.Right, placed.Covers.Left + placed.Covers.Right, 0.01);
    }

    [Fact]
    public void A_small_page_grows_only_when_asked()
    {
        Assert.Equal(100, One(new(100, 200), new() { Sheet = A4, Scaling = PageScaling.ShrinkToFit }).Covers.Width, 0.01);
        Assert.True(One(new(100, 200), new() { Sheet = A4, Scaling = PageScaling.Fit }).Covers.Width > 300);
    }

    [Fact]
    public void A_page_of_the_size_of_the_sheet_stays_in_place_at_actual_size()
    {
        var placed = One(new(A4.Width, A4.Height), new() { Sheet = A4, Scaling = PageScaling.ActualSize });
        Assert.Equal((0, 0), (Math.Round(placed.Covers.Left, 3), Math.Round(placed.Covers.Top, 3)));
        Assert.Equal(A4.Height, placed.Covers.Height, 0.01);
        Assert.True(placed.Visible.Top > 8, "What the printer cannot reach is not shown either.");
    }

    [Fact]
    public void Filling_leaves_no_white()
    {
        var placed = One(new(400, 300), new() { Sheet = Edgeless, Scaling = PageScaling.Fill });
        Assert.True(placed.Covers.Width >= A4.Width - 0.01 && placed.Covers.Height >= A4.Height - 0.01);
    }

    [Fact]
    public void The_scale_applies()
    {
        var placed = One(new(100, 200), new() { Sheet = A4, Scaling = PageScaling.Custom, ScalePercent = 150 });
        Assert.Equal((150, 300), (Math.Round(placed.Covers.Width, 2), Math.Round(placed.Covers.Height, 2)));
    }

    [Theory]
    [InlineData(PageOrientation.Automatic, 800, 600, true)]
    [InlineData(PageOrientation.Automatic, 600, 800, false)]
    [InlineData(PageOrientation.Automatic, 600, 600, false)]
    [InlineData(PageOrientation.Portrait, 800, 600, false)]
    [InlineData(PageOrientation.Landscape, 600, 800, true)]
    public void The_page_turns_when_it_should(PageOrientation orientation, double width, double height, bool turned)
    {
        var placed = One(new(width, height), new() { Sheet = A4, Orientation = orientation });
        Assert.Equal(turned, placed.Matrix.M11 == 0);
        // The top of a turned page is at the left of the sheet, its left side at the bottom.
        if (turned) Assert.True(placed.Matrix.M21 > 0 && placed.Matrix.M12 < 0);
    }

    [Theory]
    [InlineData(2, 5, 3)]
    [InlineData(4, 5, 2)]
    [InlineData(6, 6, 1)]
    [InlineData(9, 10, 2)]
    [InlineData(16, 1, 1)]
    public void Pages_share_the_sheets_without_overlapping(int perSheet, int pages, int sheets)
    {
        var plan = Plan(pages, new() { Sheet = A4, PagesPerSheet = perSheet });
        Assert.Equal(sheets, plan.Sheets.Count);
        Assert.Equal(Enumerable.Range(0, pages), plan.Sides.SelectMany(s => s.Pages).Select(p => p.PageIndex));
        AssertApart(plan);
    }

    [Theory]
    [InlineData(PageScaling.Fit)]
    [InlineData(PageScaling.Fill)]
    [InlineData(PageScaling.ActualSize)]
    [InlineData(PageScaling.Custom)]
    public void Pages_of_mixed_sizes_stay_in_their_place(PageScaling scaling)
    {
        PageSize[] sizes = [MarkedDocument.A4, new(300, 300), MarkedDocument.A4Landscape, new(2000, 100), MarkedDocument.A4];
        var settings = new LayoutSettings { Sheet = A4, PagesPerSheet = 2, Scaling = scaling, ScalePercent = 200, TwoSided = true };
        var plan = LayoutPlanner.Plan([0, 1, 2, 3, 4], p => sizes[p], settings, TestContext.Current.CancellationToken);
        Assert.Equal([2, 2, 1, 0], plan.Sides.Select(s => s.Pages.Count));
        AssertApart(plan);
    }

    [Fact]
    public void A_sheet_fed_sideways_keeps_wide_pages_upright()
    {
        var wide = SheetFormat.FromHundredthsOfMillimeter(29700, 21000);
        Assert.NotEqual(0, One(new(800, 600), new() { Sheet = wide }).Matrix.M11);
        Assert.Equal(0, One(new(600, 800), new() { Sheet = wide }).Matrix.M11);
        Assert.Equal(0, One(new(800, 600), new() { Sheet = wide, Orientation = PageOrientation.Portrait }).Matrix.M11);
    }

    [Fact]
    public void A_label_takes_as_many_pages_as_it_can_hold()
    {
        var label = new SheetFormat(100, 160, Margins.None);
        Assert.Single(Plan(16, new() { Sheet = label, PagesPerSheet = 16 }).Sheets);
        Assert.Throws<ArgumentException>(() => Plan(16, new() { Sheet = new(20, 20, Margins.None), PagesPerSheet = 16 }));
    }

    [Fact]
    public void A_page_that_cannot_be_read_is_named()
    {
        var error = Assert.Throws<DocumentException>(() => LayoutPlanner.Plan(
            [0, 4], p => p == 4 ? throw new DocumentException(DocumentError.Damaged) : MarkedDocument.A4, new() { Sheet = A4 }, TestContext.Current.CancellationToken));
        Assert.Equal((DocumentError.Damaged, 4), (error.Error, error.PageIndex));
    }

    [Fact]
    public void Planning_and_drawing_stop_when_asked()
    {
        var stopped = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() => LayoutPlanner.Plan([0], _ => MarkedDocument.A4, new() { Sheet = A4 }, stopped));
        using var document = MarkedDocument.Same(1, MarkedDocument.A4);
        Assert.Throws<OperationCanceledException>(() => SideRenderer.Draw(document, A4, new([]), 18, PixelFormat.Gray8, stopped));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-300)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void A_resolution_is_a_positive_number(double resolution)
    {
        using var document = MarkedDocument.Same(1, MarkedDocument.A4);
        Assert.Throws<ArgumentOutOfRangeException>(() => SideRenderer.Draw(document, A4, new([]), resolution, PixelFormat.Gray8, TestContext.Current.CancellationToken));
    }

    /// <summary>What each page really covers, once cut to the part it may use.</summary>
    private static void AssertApart(LayoutPlan plan)
    {
        var printable = One(MarkedDocument.A4, new() { Sheet = A4 }).Visible;
        foreach (var side in plan.Sides)
        {
            Assert.All(side.Pages, p => Assert.True(
                p.Visible.Left > printable.Left - 0.01 && p.Visible.Right < printable.Right + 0.01
                && p.Visible.Top > printable.Top - 0.01 && p.Visible.Bottom < printable.Bottom + 0.01));
            foreach (var (a, b) in side.Pages.SelectMany((a, i) => side.Pages.Skip(i + 1).Select(b => (a, b))))
                Assert.True(a.Visible.Intersect(b.Visible).IsEmpty);
        }
    }

    [Fact]
    public void Two_sided_sheets_have_a_back_even_when_blank()
    {
        var plan = Plan(3, new() { Sheet = A4, TwoSided = true });
        Assert.Equal([1, 1, 1, 0], plan.Sides.Select(s => s.Pages.Count));
        Assert.Equal(2, plan.Sheets.Count);
    }

    [Theory]
    [InlineData(true, "0 1 2 0 1 2")]
    [InlineData(false, "0 0 1 1 2 2")]
    public void Copies_repeat_whole_sheets(bool collated, string expected)
    {
        var plan = Plan(3, new() { Sheet = A4 }).Repeat(2, collated);
        Assert.Equal(expected, string.Join(' ', plan.Sides.Select(s => s.Pages[0].PageIndex)));

        Assert.Throws<ArgumentOutOfRangeException>(() => plan.Repeat(LayoutPlan.MostCopies + 1, collated));

        var twoSided = Plan(3, new() { Sheet = A4, TwoSided = true }).Repeat(2, collated);
        Assert.Equal(4, twoSided.Sheets.Count);
        Assert.All(twoSided.Sheets, s => Assert.NotNull(s.Back));
    }

    [Fact]
    public void Settings_that_make_no_sense_are_refused()
    {
        LayoutSettings[] wrong =
        [
            new() { Sheet = A4, PagesPerSheet = 3 },
            new() { Sheet = A4, ScalePercent = 5 },
            new() { Sheet = A4, Margins = Margins.Same(300) },
            new() { Sheet = A4, Margins = Margins.Same(-1) },
            new() { Sheet = A4 with { Width = double.NaN } },
        ];
        Assert.All(wrong, s => Assert.Throws<ArgumentException>(() => Plan(1, s)));
        Assert.Throws<ArgumentException>(() => Plan(0, new() { Sheet = A4 }));
    }

    private static LayoutPlan Plan(int pages, LayoutSettings settings) =>
        LayoutPlanner.Plan([.. Enumerable.Range(0, pages)], _ => MarkedDocument.A4, settings, TestContext.Current.CancellationToken);

    private static (Area Visible, Area Covers, Matrix3x2 Matrix) One(PageSize size, LayoutSettings settings)
    {
        var page = Assert.Single(Assert.Single(LayoutPlanner.Plan([0], _ => size, settings, TestContext.Current.CancellationToken).Sides).Pages);
        var a = Vector2.Transform(Vector2.Zero, page.ToSheet);
        var b = Vector2.Transform(new((float)size.Width, (float)size.Height), page.ToSheet);
        return (page.Visible, Area.FromEdges(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)), page.ToSheet);
    }
}
