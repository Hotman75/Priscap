using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents.Tests.Making;
using PrinterApp.Imaging;

namespace PrinterApp.App.Tests;

public sealed class PreviewTests : PrintTest
{
    /// <summary>
    /// Of 441 between black and white. A sharp edge may be one pixel of the preview away, which is two printed dots
    /// or a twentieth of a compared square: 22.
    /// </summary>
    private const double Tolerance = 22, Obvious = 60;

    [Theory]
    [InlineData(ColorChoice.Color, SidesChoice.OneSided, 1, 4)]
    [InlineData(ColorChoice.BlackAndWhite, SidesChoice.TwoSidedLongEdge, 1, 4)]
    [InlineData(ColorChoice.Color, SidesChoice.TwoSidedShortEdge, 2, 2)]
    public async Task The_printer_receives_what_the_preview_shows(ColorChoice color, SidesChoice sides, int pagesPerSheet, int count)
    {
        var printer = await AddPrinterAsync("printer");
        var request = await RequestAsync((await OpenPagesAsync()).Id, printer, c => c with { Color = color, Sides = sides, PagesPerSheet = pagesPerSheet });

        var preview = await Printing.PreviewAsync(request, Cancel);
        var shown = Sides(preview).Select(s => Show(s, 300)).ToList();
        Assert.True((await Printing.StartAsync(new(request, false), Cancel)).IsStarted);
        Assert.Equal(PrintStage.Completed, (await EndAsync()).Stage);

        var received = Assert.Single(Device("printer").Printed!.Documents).ReadPages().Select(Pictures.Read).ToList();
        Assert.Equal((count, count), (shown.Count, received.Count));
        for (var side = 0; side < count; side++)
        {
            Assert.InRange(Pictures.LargestDifference(shown[side], received[side]), 0, Tolerance);
            // Otherwise the comparison would prove nothing.
            Assert.True(Pictures.LargestDifference(shown[side], received[(side + 1) % count]) > Obvious);
        }
    }

    [Fact]
    public async Task Two_sides_make_one_sheet_and_a_lying_page_says_so()
    {
        var printer = await AddPrinterAsync("printer");
        var document = await OpenPagesAsync();
        var oneSided = await Printing.PreviewAsync(await RequestAsync(document.Id, printer), Cancel);
        var twoSided = await Printing.PreviewAsync(await RequestAsync(document.Id, printer, c => c with { Sides = SidesChoice.TwoSidedLongEdge, Pages = "1-3" }), Cancel);

        Assert.Equal((210, 297, 4), (oneSided.SheetWidth, oneSided.SheetHeight, oneSided.PageCount));
        Assert.Equal([false, true, false, false], oneSided.Sheets.Select(s => s.IsSideways));
        Assert.All(oneSided.Sheets, s => Assert.Null(s.Back));
        Assert.Equal((2, 3), (twoSided.Sheets.Count, twoSided.PageCount));
        Assert.Null(twoSided.Sheets[1].Back);
    }

    [Fact]
    public async Task A_new_preview_replaces_the_previous_one_and_closing_the_document_removes_the_last()
    {
        var printer = await AddPrinterAsync("printer");
        var document = await OpenPagesAsync();
        var request = await RequestAsync(document.Id, printer);
        var first = Sides(await Printing.PreviewAsync(request, Cancel)).ToList();
        var second = Sides(await Printing.PreviewAsync(request, Cancel)).ToList();

        Assert.All(first, address => Assert.Null(Content.Find(address)));
        Assert.All(second, address => Assert.NotNull(Content.Find(address)));

        Documents.Close(document.Id);
        Assert.All(second, address => Assert.Null(Content.Find(address)));
    }

    [Fact]
    public async Task Sides_that_the_paper_cannot_take_are_adapted_and_the_preview_shows_it()
    {
        var printer = await AddPrinterAsync("printer");
        var request = await RequestAsync((await OpenPagesAsync()).Id, printer, c => c with { Sides = SidesChoice.TwoSidedLongEdge, PaperType = "photographic-glossy" });
        var preview = await Printing.PreviewAsync(request, Cancel);

        Assert.Contains(PrintSettingKind.Sides, preview.Adapted);
        Assert.All(preview.Sheets, s => Assert.Null(s.Back));
    }

    [Theory]
    [InlineData("7", BridgeErrorCodes.NoSuchPage)]
    [InlineData("two", BridgeErrorCodes.PagesNotUnderstood)]
    public async Task Wrong_pages_are_explained(string pages, string code)
    {
        var printer = await AddPrinterAsync("printer");
        var request = await RequestAsync((await OpenPagesAsync()).Id, printer, c => c with { Pages = pages });

        var error = await Assert.ThrowsAsync<BridgeException>(() => Printing.PreviewAsync(request, Cancel));
        Assert.Equal(code, error.Code);
    }

    [Fact]
    public async Task A_picture_is_shown_on_its_sheet()
    {
        var printer = await AddPrinterAsync("printer");
        var picture = await OpenAsync("Photo.jpg", ImageDocuments.Photo(600, 400));
        var preview = await Printing.PreviewAsync(await RequestAsync(picture.Id, printer), Cancel);

        var image = Show(Assert.Single(preview.Sheets).Front);
        Assert.Equal(210.0 / 297, (double)image.Width / image.Height, 0.01);
    }

    [Fact]
    public async Task Saving_ink_lightens_a_picture_except_on_photo_paper()
    {
        var printer = await AddPrinterAsync("printer");
        var picture = await OpenAsync("Photo.jpg", ImageDocuments.Photo(600, 400));
        var usual = await DarknessAsync(c => c);
        Assert.InRange(await DarknessAsync(c => c with { InkSaving = InkSavingChoice.Balanced }), usual * 0.5, usual * 0.8);
        Assert.Equal(usual, await DarknessAsync(c => c with { InkSaving = InkSavingChoice.Strong, PaperType = "photographic-glossy" }), usual * 0.05);

        async Task<double> DarknessAsync(Func<PrintChoices, PrintChoices> change)
        {
            var preview = await Printing.PreviewAsync(await RequestAsync(picture.Id, printer, change), Cancel);
            return Show(Assert.Single(preview.Sheets).Front).Pixels.ToArray().Average(b => 255.0 - b);
        }
    }

    [Fact]
    public async Task The_last_preview_asked_for_wins_whichever_is_ready_first()
    {
        var printer = await AddPrinterAsync("printer");
        var document = await OpenPagesAsync();
        var slow = await RequestAsync(document.Id, printer);
        var quick = slow with { Choices = slow.Choices with { Pages = "1" } };
        for (var i = 0; i < 10; i++)
        {
            var first = Printing.PreviewAsync(slow, Cancel);
            var last = Printing.PreviewAsync(quick, Cancel);
            Assert.All(Sides(await last), address => Assert.NotNull(Content.Find(address)));
            try
            {
                Assert.All(Sides(await first), address => Assert.Null(Content.Find(address)));
            }
            catch (BridgeException ex)
            {
                Assert.Equal(BridgeErrorCodes.Canceled, ex.Code);
            }
            Assert.All(Sides(await last), address => Assert.NotNull(Content.Find(address)));
        }
    }

    private static IEnumerable<string> Sides(PrintPreview preview) => preview.Sheets.SelectMany(s => s.Back is null ? [s.Front] : new[] { s.Front, s.Back });

    private PixelImage Show(string address, int dotsPerInch = 100)
    {
        using var picture = Content.Find(address)!.Open();
        return Pictures.Read(picture, dotsPerInch);
    }
}
