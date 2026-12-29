using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents.Tests.Making;

namespace PrinterApp.App.Tests;

public sealed class InkGainTests : PrintTest
{
    [Fact]
    public async Task A_picture_gains_more_with_the_stronger_saving()
    {
        var picture = (await OpenAsync("Photo.jpg", ImageDocuments.Photo(600, 400))).Id;
        var balanced = await GainAsync(picture, c => c with { InkSaving = InkSavingChoice.Balanced });
        var strong = await GainAsync(picture, c => c with { InkSaving = InkSavingChoice.Strong });

        Assert.InRange(balanced!.Value, 20, 60);
        Assert.InRange(strong!.Value, balanced.Value + 10, 90);
    }

    [Fact]
    public async Task Black_and_white_is_measured_too()
    {
        var picture = (await OpenAsync("Photo.jpg", ImageDocuments.Photo(600, 400))).Id;
        Assert.InRange((await GainAsync(picture, c => c with { Color = ColorChoice.BlackAndWhite, InkSaving = InkSavingChoice.Strong }))!.Value, 30, 90);
    }

    [Fact]
    public async Task Nothing_is_announced_without_saving_on_photo_paper_or_for_a_sheet_that_is_not_there()
    {
        var picture = (await OpenAsync("Photo.jpg", ImageDocuments.Photo(600, 400))).Id;
        Assert.Null(await GainAsync(picture, c => c));
        Assert.Null(await GainAsync(picture, c => c with { InkSaving = InkSavingChoice.Strong, PaperType = "photographic-glossy" }));
        Assert.Null(await GainAsync(picture, c => c with { InkSaving = InkSavingChoice.Strong }, sheet: 1));
        Assert.Null(await GainAsync(picture, c => c with { InkSaving = InkSavingChoice.Strong }, sheet: -1));
    }

    [Fact]
    public async Task Each_sheet_has_its_own_gain_with_its_back_and_a_blank_one_has_none()
    {
        var pdf = new PdfBuilder();
        foreach (var drawing in new[] { "0 G 1 w 40 700 m 500 700 l S", "0.2 0.4 0.8 rg 60 200 400 400 re f", "" }) pdf.AddPage("/MediaBox [0 0 595 842]", drawing);
        var pages = (await OpenAsync("Pages.pdf", pdf.Build())).Id;
        PrintChoices Strong(PrintChoices c) => c with { InkSaving = InkSavingChoice.Strong };

        var lines = await GainAsync(pages, Strong);
        var solid = await GainAsync(pages, Strong, sheet: 1);
        Assert.InRange(lines!.Value, 0, 10);
        Assert.InRange(solid!.Value, 30, 90);
        Assert.Null(await GainAsync(pages, Strong, sheet: 2));
        Assert.InRange((await GainAsync(pages, c => Strong(c) with { Sides = SidesChoice.TwoSidedLongEdge }))!.Value, 30, 90);
    }

    [Fact]
    public async Task A_closed_document_has_no_gain()
    {
        var pages = (await OpenPagesAsync()).Id;
        Documents.Close(pages);
        await Assert.ThrowsAsync<BridgeException>(() => GainAsync(pages, c => c with { InkSaving = InkSavingChoice.Strong }));
    }

    private async Task<int?> GainAsync(string document, Func<PrintChoices, PrintChoices> change, int sheet = 0)
    {
        var printer = await AddPrinterAsync("printer");
        return (await Printing.InkGainAsync(new(await RequestAsync(document, printer, change), sheet), Cancel)).Percent;
    }
}
