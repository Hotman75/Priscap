using System.Numerics;
using PrinterApp.App.Tests.Tools;
using PrinterApp.App.Work;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;
using PrinterApp.Documents.Tests.Making;
using PrinterApp.Imaging;
using PrinterApp.Tests;
using PrinterApp.TextEdit.Tests.Tools;

namespace PrinterApp.App.Tests;

/// <summary>An open document whose pages are corrected before they are printed.</summary>
public sealed class PrintDeskTests : ScanTest
{
    private readonly Sheets _sheets = new();
    private readonly string _id;

    public PrintDeskTests() => _id = Documents.Shelf.Add("Letter.pdf", _sheets);

    private WorkDocument OnDesk => DocumentOn(PageDesk.Print);

    [Fact]
    public void Shows_the_pages_of_the_document_with_nothing_to_undo()
    {
        var document = Work.Take(_id).Document!;

        Assert.Equal(("Letter.pdf", 2), (document.Name, document.Pages.Count));
        Assert.Equal((null, null), (document.Undo, document.Redo));
        Assert.NotNull(Work.TryHold());
    }

    [Fact]
    public async Task The_corrected_pages_of_a_file_of_the_phone_are_held_as_the_file_was()
    {
        using var folder = new TemporaryFolder();
        var path = Path.Combine(folder.Root, "Letter.pdf");
        await File.WriteAllBytesAsync(path, PageDocuments.MixedSizes(), Cancel);
        var received = (await Documents.OpenDroppedAsync(Documents.Offer(path), Cancel)).Document!.Id;
        Work.Take(received);
        var corrected = Work.ToPrint(PageDesk.Print, Cancel).Id;
        Documents.Close(received);
        Assert.True(Documents.HoldsReceived);

        Documents.Close(corrected);
        Assert.False(Documents.HoldsReceived);
    }

    [Fact]
    public void Refuses_a_document_that_was_closed()
    {
        Documents.Shelf.Remove(_id);

        Assert.Equal(BridgeErrorCodes.DocumentGone, Assert.Throws<BridgeException>(() => Work.Take(_id)).Code);
    }

    [Fact]
    public void Prints_the_corrected_pages_and_goes_on_correcting_them()
    {
        Work.Take(_id);
        Write("Bernard");
        Assert.Null(Work.TryHold());

        var corrected = Work.ToPrint(PageDesk.Print, Cancel);
        Documents.Shelf.Remove(_id);

        Assert.Equal(("Letter.pdf", 2, false, false), (corrected.Name, corrected.PageCount, corrected.IsIncomplete, corrected.IsSigned));
        Assert.Equal(1, Work.Take(corrected.Id).Document!.Pages[0].Corrections);
        Work.Undo(PageDesk.Print);
        Assert.Equal(0, OnDesk.Pages[0].Corrections);
        Assert.False(_sheets.IsClosed);
    }

    [Fact]
    public void Has_nothing_left_to_lose_once_printed()
    {
        Work.Take(_id);
        Write("Bernard");
        Work.NotePrinted(Work.ToPrint(PageDesk.Print, Cancel).Id);

        Assert.NotNull(Work.TryHold());
    }

    [Fact]
    public void Knows_that_its_pages_were_printed_with_those_of_another_document()
    {
        Work.Take(_id);
        Write("Bernard");
        var corrected = Work.ToPrint(PageDesk.Print, Cancel).Id;
        var joined = Documents.Join([Documents.Shelf.Add("Other.pdf", new Sheets()), corrected], Cancel).Id;

        using (var loan = Documents.Shelf.Borrow(joined))
            foreach (var id in loan.Ids) Work.NotePrinted(id);

        Assert.NotNull(Work.TryHold());
    }

    [Fact]
    public void Lets_go_of_the_document_when_it_is_closed()
    {
        Work.Take(_id);
        Write("Bernard");
        var corrected = Work.ToPrint(PageDesk.Print, Cancel).Id;
        Documents.Shelf.Remove(_id);
        Documents.Shelf.Remove(corrected);

        Assert.Null(DocumentOn(PageDesk.Print));
        Assert.True(_sheets.IsClosed);
        Assert.NotNull(Work.TryHold());
    }

    [Fact]
    public void Another_document_takes_the_place_of_the_first()
    {
        Work.Take(_id);
        Write("Bernard");
        using var others = new Sheets();

        var document = Work.Take(Documents.Shelf.Add("Other.pdf", others)).Document!;

        Assert.Equal(("Other.pdf", 0), (document.Name, document.Pages[0].Corrections));
    }

    [Fact]
    public async Task Is_not_a_place_to_scan_to() =>
        Assert.Equal(BridgeErrorCodes.InvalidRequest, (await Assert.ThrowsAsync<BridgeException>(async () => await StartAsync(await AddPrinterAsync("scanner"), PageDesk.Print))).Code);

    private void Write(string text) =>
        Work.Correct(new(PageDesk.Print, OnDesk.Pages[0].Id, 0, FakeTextRecognizer.Word, text, null), Cancel);

    private sealed class Sheets : IOpenDocument
    {
        private readonly IOpenDocument _picture;

        public Sheets()
        {
            using var paper = new Paper(1700, 2400);
            paper.Write(FakeTextRecognizer.Word, 170, 480, size: 97);
            var file = new MemoryStream();
            PngEncoder.Encode(paper.Scan(), 200, file);
            file.Position = 0;
            _picture = DocumentOpener.Open(file);
        }

        public bool IsClosed { get; private set; }

        public int PageCount => 2;

        public PageSize GetPageSize(int pageIndex) => _picture.GetPageSize(0);

        public void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default) =>
            _picture.DrawPage(0, target, toTarget, clip, cancellation);

        public void Dispose()
        {
            IsClosed = true;
            _picture.Dispose();
        }
    }
}
