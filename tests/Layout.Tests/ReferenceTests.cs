using PrinterApp.Documents;
using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Imaging;
using PrinterApp.Imaging.Ink;
using PrinterApp.Tests;

namespace PrinterApp.Layout.Tests;

/// <summary>One picture for each setting: every side it gives, next to each other.</summary>
public class ReferenceTests
{
    private const double Resolution = 18;
    private static readonly SheetFormat A4 = SheetFormat.FromHundredthsOfMillimeter(21000, 29700, 600, 600, 600, 1200);
    private static readonly SheetFormat Photo = SheetFormat.FromHundredthsOfMillimeter(10000, 15000);
    private static readonly PageSize Small = new(400, 500);

    public static TheoryData<string> Names => [.. Cases.Keys];

    private static readonly Dictionary<string, (MarkedDocument Document, LayoutSettings Settings)> Cases = new()
    {
        ["fit"] = (MarkedDocument.Same(1, Small), new() { Sheet = A4 }),
        ["shrink-to-fit"] = (MarkedDocument.Same(1, Small), new() { Sheet = A4, Scaling = PageScaling.ShrinkToFit }),
        ["actual-size"] = (MarkedDocument.Same(1, MarkedDocument.A4), new() { Sheet = A4, Scaling = PageScaling.ActualSize }),
        ["fill-borderless"] = (MarkedDocument.Same(1, Small), new() { Sheet = Photo, Scaling = PageScaling.Fill }),
        ["scale-50"] = (MarkedDocument.Same(1, MarkedDocument.A4), new() { Sheet = A4, Scaling = PageScaling.Custom, ScalePercent = 50 }),
        ["margins"] = (MarkedDocument.Same(1, MarkedDocument.A4), new() { Sheet = A4, Margins = new(120, 0, 20, 0) }),
        ["orientation-automatic"] = (new(MarkedDocument.A4, MarkedDocument.A4Landscape), new() { Sheet = A4 }),
        ["orientation-portrait"] = (MarkedDocument.Same(1, MarkedDocument.A4Landscape), new() { Sheet = A4, Orientation = PageOrientation.Portrait }),
        ["orientation-landscape"] = (MarkedDocument.Same(1, MarkedDocument.A4), new() { Sheet = A4, Orientation = PageOrientation.Landscape }),
        ["2-per-sheet"] = (MarkedDocument.Same(3, MarkedDocument.A4), new() { Sheet = A4, PagesPerSheet = 2 }),
        ["2-per-sheet-landscape-pages"] = (MarkedDocument.Same(2, MarkedDocument.A4Landscape), new() { Sheet = A4, PagesPerSheet = 2 }),
        ["4-per-sheet"] = (MarkedDocument.Same(4, MarkedDocument.A4), new() { Sheet = A4, PagesPerSheet = 4 }),
        ["6-per-sheet"] = (MarkedDocument.Same(6, MarkedDocument.A4), new() { Sheet = A4, PagesPerSheet = 6 }),
        ["9-per-sheet"] = (MarkedDocument.Same(9, MarkedDocument.A4), new() { Sheet = A4, PagesPerSheet = 9 }),
        ["16-per-sheet"] = (MarkedDocument.Same(16, MarkedDocument.A4), new() { Sheet = A4, PagesPerSheet = 16 }),
        ["two-sided"] = (MarkedDocument.Same(3, MarkedDocument.A4), new() { Sheet = A4, TwoSided = true }),
    };

    [Theory]
    [MemberData(nameof(Names))]
    public void Each_setting_draws_as_expected(string name)
    {
        var (document, settings) = Cases[name];
        Reference.Check(SideBySide(document, settings), name, "layout");
    }

    [Theory]
    [InlineData(1, PageOrientation.Automatic)]
    [InlineData(1, PageOrientation.Landscape)]
    [InlineData(2, PageOrientation.Automatic)]
    [InlineData(4, PageOrientation.Automatic)]
    public void Bands_give_the_same_drawing_as_the_whole_side(int perSheet, PageOrientation orientation)
    {
        using var document = DocumentOpener.Open(Path.Combine(SourceTree.Root, "tests", "Fixtures", "documents", "text-embedded.pdf"), null, TestContext.Current.CancellationToken);
        var plan = LayoutPlanner.Plan([.. Enumerable.Repeat(0, perSheet)], document.GetPageSize, new() { Sheet = A4, PagesPerSheet = perSheet, Orientation = orientation }, TestContext.Current.CancellationToken);
        var side = plan.Sides.First();
        var cancellation = TestContext.Current.CancellationToken;
        var whole = SideRenderer.Draw(document, A4, side, 100, PixelFormat.Gray8, cancellation);

        var joined = PixelImage.Create(whole.Width, whole.Height, PixelFormat.Gray8);
        for (var line = 0; line < whole.Height; line += 97)
        {
            var band = PixelImage.Create(whole.Width, Math.Min(97, whole.Height - line), PixelFormat.Gray8);
            SideRenderer.DrawBand(document, side, 100, band, line, cancellation);
            band.Pixels.Span.CopyTo(joined.Pixels.Span[(line * whole.BytesPerLine)..]);
        }
        Assert.Contains(whole.Pixels.ToArray(), p => p < 100);
        // The smoothing of a curve cut by the edge of a band may round one level differently, which nobody can see.
        var worst = whole.Pixels.ToArray().Zip(joined.Pixels.ToArray(), (a, b) => Math.Abs(a - b)).Max();
        Assert.InRange(worst, 0, 1);
    }

    [Theory]
    [InlineData("pictures.pdf")]
    [InlineData("transparency.pdf")]
    public void With_less_ink_too_bands_give_the_same_drawing(string file)
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var document = DocumentOpener.Open(Path.Combine(SourceTree.Root, "tests", "Fixtures", "documents", file), null, cancellation);
        var side = LayoutPlanner.Plan([0], document.GetPageSize, new() { Sheet = A4 }, cancellation).Sides.First();
        var usual = SideRenderer.Draw(document, A4, side, 100, PixelFormat.Rgb24, cancellation);
        var whole = new SideDrawer(document, A4, side, InkSaving.Balanced).Draw(100, PixelFormat.Rgb24, cancellation);
        Assert.InRange(InkMeter.Measure(whole), 0, InkMeter.Measure(usual) * 0.95);

        var banded = new SideDrawer(document, A4, side, InkSaving.Balanced);
        for (var line = 0; line < whole.Height; line += 97)
        {
            var band = PixelImage.Create(whole.Width, Math.Min(97, whole.Height - line), PixelFormat.Rgb24);
            banded.DrawBand(100, band, line, cancellation);
            var expected = whole.Pixels.Slice(line * whole.BytesPerLine, band.Pixels.Length).ToArray();
            // A few pixels on the edge of a turned picture may fall on either side.
            Assert.InRange(expected.Zip(band.Pixels.ToArray(), (a, b) => Math.Abs(a - b)).Count(gap => gap > 2), 0, expected.Length / 100);
        }
    }

    [Fact]
    public void Without_saving_nothing_changes()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var document = MarkedDocument.Same(1, MarkedDocument.A4);
        var side = LayoutPlanner.Plan([0], document.GetPageSize, new() { Sheet = A4 }, cancellation).Sides.First();
        Assert.Equal(
            SideRenderer.Draw(document, A4, side, 50, PixelFormat.Rgb24, cancellation).Pixels.ToArray(),
            new SideDrawer(document, A4, side, InkSaving.None).Draw(50, PixelFormat.Rgb24, cancellation).Pixels.ToArray());
    }

    private static PixelImage SideBySide(MarkedDocument document, LayoutSettings settings)
    {
        var plan = LayoutPlanner.Plan([.. Enumerable.Range(0, document.PageCount)], document.GetPageSize, settings, TestContext.Current.CancellationToken);
        var sides = plan.Sides.Select(s => SideRenderer.Draw(document, plan.Format, s, Resolution, PixelFormat.Rgb24, TestContext.Current.CancellationToken)).ToArray();
        const int space = 4;
        var all = PixelImage.Create(sides.Sum(s => s.Width + space) - space, sides[0].Height, PixelFormat.Rgb24);
        all.Pixels.Span.Fill(128);
        for (var y = 0; y < all.Height; y++)
        {
            var x = 0;
            foreach (var side in sides)
            {
                side.Line(y).CopyTo(all.Line(y)[(x * 3)..]);
                x += side.Width + space;
            }
        }
        return all;
    }
}
