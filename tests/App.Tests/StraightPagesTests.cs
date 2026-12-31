using PrinterApp.App.Work;
using PrinterApp.Editing;
using PrinterApp.Editing.Pages;
using PrinterApp.Editing.Tests.Tools;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class StraightPagesTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(2, 0)]
    [InlineData(-3, 0)]
    [InlineData(2, 1)]
    public void Straightens_a_page_left_askew_without_changing_the_document(double slant, int turns)
    {
        using var document = Sheet().Scan(Store(), slant, turns);
        var before = document.Pages;

        var straight = Assert.Single(StraightPages.Of(document, before, Cancel));

        Assert.Equal((0, turns), (straight.Geometry.Slant, straight.Geometry.Turns), (a, b) => Math.Abs(a.Item1 - b.Item1) < 0.2 && a.Item2 == b.Item2);
        Assert.Equal(before[0].Id, straight.Id);
        Assert.Equal(before, document.Pages);
    }

    [Fact]
    public void Leaves_a_straight_page_and_a_cropped_one_as_they_are()
    {
        using var straight = Sheet().Scan(Store());
        using var cropped = Sheet().Scan(Store(), 2);
        cropped.Crop(new HashSet<int> { cropped.Pages[0].Id }, new CropBox(0.05, 0.05, 0.9, 0.9));

        Assert.Equal(straight.Pages, StraightPages.Of(straight, straight.Pages, Cancel));
        Assert.Equal(cropped.Pages, StraightPages.Of(cropped, cropped.Pages, Cancel));
    }

    public void Dispose() => _folder.Dispose();

    private static PaperSheet Sheet() => new PaperSheet().Write(150, 160, 900, 30);

    private WorkStore Store() => new(_folder[Guid.NewGuid().ToString("N")], TimeProvider.System, _ => { });
}
