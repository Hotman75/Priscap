using PrinterApp.App.Documents;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents.Tests.Making;
using PrinterApp.Imaging;

namespace PrinterApp.App.Tests;

public sealed class JoinedDocumentTests : PrintTest
{
    private const double Obvious = 60;

    [Fact]
    public async Task Documents_printed_together_never_share_a_sheet()
    {
        var printer = await AddPrinterAsync("printer");
        var joined = await JoinAsync();
        Assert.Equal(("First.pdf + 1", 8), (joined.Name, joined.PageCount));

        // Three pages of the first and two of the second.
        var twoSided = await RequestAsync(joined.Id, printer, c => c with { Sides = SidesChoice.TwoSidedLongEdge, Pages = "1-3,5-6" });
        var preview = await Printing.PreviewAsync(twoSided, Cancel);
        Assert.Equal([true, false, true], preview.Sheets.Select(s => s.Back is not null));
        Assert.Equal(5, preview.PageCount);

        var severalPerSide = await RequestAsync(joined.Id, printer, c => c with { PagesPerSheet = 2, Pages = "1-3,5-6" });
        Assert.Equal(3, (await Printing.PreviewAsync(severalPerSide, Cancel)).Sheets.Count);
    }

    [Fact]
    public async Task The_printer_gets_one_job_with_a_white_back_between_two_documents()
    {
        var printer = await AddPrinterAsync("printer");
        var joined = await JoinAsync();
        var request = await RequestAsync(joined.Id, printer, c => c with { Sides = SidesChoice.TwoSidedLongEdge, Pages = "1,5" });
        Assert.True((await Printing.StartAsync(new(request, false), Cancel)).IsStarted);
        Assert.Equal(PrintStage.Completed, (await EndAsync()).Stage);

        var sides = Assert.Single(Device("printer").Printed!.Documents).ReadPages().Select(Pictures.Read).ToList();
        Assert.Equal(3, sides.Count);
        Assert.True(Pictures.LargestDifference(sides[0], sides[1]) > Obvious);
        // The same page of the same file, once in each document.
        Assert.Equal(0, Pictures.LargestDifference(sides[0], sides[2]));
    }

    [Fact]
    public async Task Closing_the_parts_leaves_the_whole_and_closing_the_whole_frees_the_files()
    {
        var printer = await AddPrinterAsync("printer");
        var (first, second) = (await OpenAsync("First.pdf", PageDocuments.MixedSizes()), await OpenAsync("Second.pdf", PageDocuments.MixedSizes()));
        var joined = Documents.Join([first.Id, second.Id], Cancel);
        Documents.Close(first.Id);
        Documents.Close(second.Id);
        Assert.Equal(8, (await Printing.PreviewAsync(await RequestAsync(joined.Id, printer), Cancel)).PageCount);

        Documents.Close(joined.Id);
        File.Delete(Picker.Next!);
    }

    [Fact]
    public async Task Only_open_documents_can_be_joined_and_the_others_are_given_back()
    {
        var first = await OpenAsync("First.pdf", PageDocuments.MixedSizes());
        Assert.Equal(BridgeErrorCodes.InvalidRequest, Refusal(first.Id));
        Assert.Equal(BridgeErrorCodes.InvalidRequest, Refusal([.. Enumerable.Repeat(first.Id, DocumentsService.MostJoined + 1)]));
        Assert.Equal(BridgeErrorCodes.DocumentGone, Refusal(first.Id, "gone"));
        Assert.Equal(BridgeErrorCodes.InvalidRequest, Refusal(first.Id, Documents.Join([first.Id, first.Id], Cancel).Id));

        Documents.CloseAll();
        // Windows refuses to delete a file that is still held.
        File.Delete(Picker.Next!);
    }

    [Fact]
    public async Task Documents_joined_for_nobody_are_not_kept()
    {
        var first = await OpenAsync("First.pdf", PageDocuments.MixedSizes());
        var second = await OpenAsync("Second.pdf", PageDocuments.MixedSizes());
        Assert.Throws<OperationCanceledException>(() => Documents.Join([first.Id, second.Id], new CancellationToken(canceled: true)));
        Documents.Close(first.Id);
        Documents.Close(second.Id);
        // Windows refuses to delete a file that is still held.
        File.Delete(Picker.Next!);
    }

    private string Refusal(params string[] ids) => Assert.Throws<BridgeException>(() => Documents.Join(ids, Cancel)).Code;

    private async Task<OpenedDocument> JoinAsync() => Documents.Join(
        [(await OpenAsync("First.pdf", PageDocuments.MixedSizes())).Id, (await OpenAsync("Second.pdf", PageDocuments.MixedSizes())).Id], Cancel);
}
