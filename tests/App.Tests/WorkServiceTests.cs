using PrinterApp.App.Tests.Tools;
using PrinterApp.App.Work;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;

namespace PrinterApp.App.Tests;

public sealed class WorkServiceTests : ScanTest
{
    [Fact]
    public async Task Changes_pages_and_takes_the_change_back()
    {
        await ScanThreeAsync();
        var before = DocumentOn().Pages;

        Work.Turn(new(PageDesk.Scan, [before[0].Id], 1));

        var turned = DocumentOn();
        Assert.Equal((before[0].Height, before[0].Width), (turned.Pages[0].Width, turned.Pages[0].Height));
        Assert.NotEqual(before[0].Thumbnail, turned.Pages[0].Thumbnail);
        Assert.Equal(before[1].Thumbnail, turned.Pages[1].Thumbnail);
        Assert.Equal(PageEdit.Turn, turned.Undo);
        Assert.Null(Content.Find(before[0].Thumbnail));

        Work.Undo(PageDesk.Scan);
        Assert.Equal(before[0].Width, DocumentOn().Pages[0].Width);
        Assert.Equal(PageEdit.Turn, DocumentOn().Redo);
    }

    [Fact]
    public async Task Crops_a_turned_page_where_the_user_sees_it()
    {
        await ScanThreeAsync();
        var page = DocumentOn().Pages[0].Id;
        Work.Crop(new(PageDesk.Scan, [page], null));
        Work.Turn(new(PageDesk.Scan, [page], 1));
        var frame = new CropFrame(0.1, 0.2, 0.5, 0.25);

        Work.Crop(new(PageDesk.Scan, [page], frame));

        var crop = DocumentOn().Pages[0].Crop!;
        Assert.Equal(frame.Left, crop.Left, 3);
        Assert.Equal(frame.Top, crop.Top, 3);
        Assert.Equal(frame.Width, crop.Width, 3);
        Assert.Equal(frame.Height, crop.Height, 3);
    }

    [Fact]
    public async Task Draws_pages_that_the_interface_can_show()
    {
        await ScanThreeAsync();

        using var picture = Content.Find(DocumentOn().Pages[0].Thumbnail)!.Open();

        Assert.Equal(0xFF, picture.ReadByte());
        Assert.Equal(0xD8, picture.ReadByte());
    }

    [Fact]
    public async Task Saves_next_to_a_file_of_the_same_name()
    {
        await ScanThreeAsync();
        File.WriteAllText(Path.Combine(System.Documents, "Letter.pdf"), "mine");

        var saved = Work.Save(Order("Letter.pdf"), Cancel);

        Assert.Equal(("Letter (2).pdf", "documents", 1), (saved.Name, saved.Folder, saved.Files));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(System.Documents, "Letter.pdf")));
        Assert.Equal(saved.Bytes, new FileInfo(Path.Combine(System.Documents, "Letter (2).pdf")).Length);
        Assert.Equal(2, Directory.GetFiles(System.Documents).Length);
        Assert.True(DocumentOn().IsSaved);
        Work.ShowSaved();
        Assert.EndsWith("Letter (2).pdf", System.Shown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Saves_pictures_one_by_one_under_one_name()
    {
        await ScanThreeAsync();
        File.WriteAllText(Path.Combine(System.Documents, "Trip - 2.jpg"), "mine");

        var order = Order("Trip") with { Format = SaveFormat.Jpeg };
        var saved = Work.Save(order, Cancel);

        Assert.Equal(("Trip (2) - 1.jpg", 3), (saved.Name, saved.Files));
        Assert.Equal(saved.Bytes, Work.Measure(order, Cancel).Bytes);
    }

    [Fact]
    public async Task Measures_a_pdf_without_saving_it()
    {
        await ScanThreeAsync();

        var measure = Work.Measure(Order("Letter"), Cancel);

        Assert.True(measure is { Bytes: > 1000, Fits: true });
        Assert.Empty(Directory.GetFiles(System.Documents));
        Assert.False(DocumentOn().IsSaved);
    }

    [Fact]
    public async Task Reads_each_page_once_to_make_a_pdf_searchable()
    {
        await ScanThreeAsync();
        var order = Order("Letter") with { Format = SaveFormat.SearchablePdf };

        var measure = Work.Measure(order, Cancel);
        var saved = Work.Save(order, Cancel);

        Assert.Equal(new("fr", "fr-FR"), Work.TextLanguages);
        Assert.Equal((3, "Letter.pdf", measure.Bytes), (Recognizer.PagesRead, saved.Name, saved.Bytes));
        Assert.True(saved.Bytes > Work.Measure(Order("Letter"), Cancel).Bytes);
        using var document = DocumentOpener.Open(Path.Combine(System.Documents, "Letter.pdf"), null, Cancel);
        Assert.Equal(3, document.PageCount);

        Work.Turn(new(PageDesk.Scan, [DocumentOn().Pages[0].Id], 1));
        Work.Measure(order, Cancel);
        Assert.Equal(4, Recognizer.PagesRead);
    }

    [Fact]
    public async Task Saves_all_the_pages_in_one_tiff_file()
    {
        await ScanThreeAsync();
        var order = Order("Letter") with { Format = SaveFormat.Tiff };

        var measure = Work.Measure(order, Cancel);
        var saved = Work.Save(order, Cancel);

        Assert.Equal(("Letter.tif", 1, measure.Bytes), (saved.Name, saved.Files, saved.Bytes));
        Assert.Equal([.. "II*\0"u8], File.ReadAllBytes(Path.Combine(System.Documents, "Letter.tif")).Take(4));
    }

    [Fact]
    public async Task Saves_a_file_to_be_archived()
    {
        await ScanThreeAsync();
        var order = Order("Letter") with { Format = SaveFormat.ArchivePdf };

        var measure = Work.Measure(order, Cancel);
        var saved = Work.Save(order, Cancel);

        Assert.Equal(("Letter.pdf", 1, measure.Bytes), (saved.Name, saved.Files, saved.Bytes));
        Assert.True(File.ReadAllBytes(Path.Combine(System.Documents, "Letter.pdf")).AsSpan().IndexOf("pdfaid:part"u8) > 0);
        Assert.Equal(0, Recognizer.PagesRead);
    }

    [Theory]
    [InlineData(SaveFormat.Word, "Letter.docx")]
    [InlineData(SaveFormat.OpenDocument, "Letter.odt")]
    [InlineData(SaveFormat.PlainText, "Letter.txt")]
    [InlineData(SaveFormat.Markdown, "Letter.md")]
    [InlineData(SaveFormat.WebPage, "Letter.html")]
    [InlineData(SaveFormat.Epub, "Letter.epub")]
    [InlineData(SaveFormat.Slides, "Letter.pptx")]
    public async Task Saves_the_text_of_all_the_pages_in_one_file(SaveFormat format, string name)
    {
        await ScanThreeAsync();
        var order = Order("Letter") with { Format = format };

        var measure = Work.Measure(order, Cancel);
        var saved = Work.Save(order, Cancel);

        Assert.Equal((name, 1, 3), (saved.Name, saved.Files, Recognizer.PagesRead));
        // A book holds a number and a time of its own, that do not always shrink the same.
        Assert.InRange(saved.Bytes - measure.Bytes, format == SaveFormat.Epub ? -40 : 0, format == SaveFormat.Epub ? 40 : 0);
        var file = Path.Combine(System.Documents, name);
        if (format is SaveFormat.PlainText or SaveFormat.Markdown) Assert.Equal("Bonjour\r\n\r\nBonjour\r\n\r\nBonjour\r\n", File.ReadAllText(file));
        else if (format == SaveFormat.WebPage) Assert.Contains("<html lang=\"fr-FR\"", File.ReadAllText(file), StringComparison.Ordinal);
        else Assert.Equal([.. "PK"u8], File.ReadAllBytes(file).Take(2));
    }

    [Fact]
    public async Task Saves_the_pages_with_their_layout_as_one_web_page()
    {
        await ScanThreeAsync();
        var order = Order("Letter") with { Format = SaveFormat.WebLayout };

        var measure = Work.Measure(order, Cancel);
        var saved = Work.Save(order, Cancel);

        Assert.Equal(("Letter.html", 1, measure.Bytes), (saved.Name, saved.Files, saved.Bytes));
        var page = File.ReadAllText(Path.Combine(System.Documents, "Letter.html"));
        Assert.Contains("<html lang=\"fr-FR\"", page, StringComparison.Ordinal);
        Assert.Equal(3, page.Split(FakeTextRecognizer.Word).Length - 1);
        Assert.True(DocumentOn().IsSaved);
    }

    [Theory]
    [InlineData(SaveFormat.Excel, ".xlsx")]
    [InlineData(SaveFormat.OpenSpreadsheet, ".ods")]
    [InlineData(SaveFormat.Csv, ".csv")]
    public async Task Saves_the_pages_as_one_spreadsheet(SaveFormat format, string extension)
    {
        await ScanThreeAsync();

        var saved = Work.Save(Order("Letter") with { Format = format }, Cancel);

        Assert.Equal(("Letter" + extension, 1), (saved.Name, saved.Files));
        var file = Path.Combine(System.Documents, saved.Name);
        Assert.Equal(new FileInfo(file).Length, saved.Bytes);
        if (format == SaveFormat.Csv) Assert.Equal(3, File.ReadAllText(file).Split(FakeTextRecognizer.Word).Length - 1);
        else Assert.Equal([.. "PK"u8], File.ReadAllBytes(file).Take(2));
        Assert.True(DocumentOn().IsSaved);
    }

    [Fact]
    public async Task Saves_each_page_as_a_drawing_of_its_own()
    {
        await ScanThreeAsync();

        Work.Save(Order("Letter") with { Format = SaveFormat.Svg }, Cancel);

        var files = Directory.GetFiles(System.Documents);
        Assert.Equal(3, files.Length);
        Assert.All(files, f => Assert.Equal(".svg", Path.GetExtension(f)));
        Assert.All(files, f => Assert.StartsWith("<?xml", File.ReadAllText(f), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(SaveFormat.Word)]
    [InlineData(SaveFormat.WebPage)]
    [InlineData(SaveFormat.Excel)]
    public async Task Does_not_save_the_text_of_pages_without_any(SaveFormat format)
    {
        await ScanThreeAsync();
        Recognizer.FindsNothing = true;

        var refusal = Assert.Throws<BridgeException>(() => Work.Save(Order("Letter") with { Format = format }, Cancel));

        Assert.Equal(BridgeErrorCodes.NoTextFound, refusal.Code);
        Assert.Empty(Directory.GetFiles(System.Documents));
        Assert.False(DocumentOn().IsSaved);
    }

    [Fact]
    public async Task Saves_pages_without_a_word_as_a_web_page_of_pictures()
    {
        await ScanThreeAsync();
        Recognizer.FindsNothing = true;

        var saved = Work.Save(Order("Photos") with { Format = SaveFormat.WebLayout }, Cancel);

        Assert.Contains("data:image/", File.ReadAllText(Path.Combine(System.Documents, saved.Name)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Does_not_save_a_web_page_of_blank_pages()
    {
        await ScanThreeAsync();
        Recognizer.FindsNothing = true;
        Work.Crop(new(PageDesk.Scan, [.. DocumentOn().Pages.Select(p => p.Id)], new CropFrame(0.1, 0.075, 0.5, 0.03)));

        var refusal = Assert.Throws<BridgeException>(() => Work.Save(Order("Photos") with { Format = SaveFormat.WebLayout }, Cancel));

        Assert.Equal(BridgeErrorCodes.NoTextFound, refusal.Code);
        Assert.Empty(Directory.GetFiles(System.Documents));
    }

    [Fact]
    public async Task Neither_weighs_nor_saves_a_text_when_no_language_can_be_read()
    {
        await ScanThreeAsync();
        Recognizer.Installed = null;
        var order = Order("Letter") with { Format = SaveFormat.Word };

        Assert.Equal(BridgeErrorCodes.TextNotRead, Assert.Throws<BridgeException>(() => Work.Measure(order, Cancel)).Code);
        Assert.Equal(BridgeErrorCodes.TextNotRead, Assert.Throws<BridgeException>(() => Work.Save(order, Cancel)).Code);
        Assert.Empty(Directory.GetFiles(System.Documents));
    }

    [Fact]
    public async Task Weighs_but_does_not_save_a_searchable_pdf_when_no_language_can_be_read()
    {
        await ScanThreeAsync();
        Recognizer.Installed = null;
        var order = Order("Letter") with { Format = SaveFormat.SearchablePdf };

        var measure = Work.Measure(order, Cancel);
        var refusal = Assert.Throws<BridgeException>(() => Work.Save(order, Cancel));

        Assert.Equal(new("fr", null), Work.TextLanguages);
        Assert.True(measure.Bytes > 1000);
        Assert.Equal(BridgeErrorCodes.TextNotRead, refusal.Code);
        Assert.Empty(Directory.GetFiles(System.Documents));
    }

    [Fact]
    public async Task Says_when_the_text_cannot_be_read()
    {
        await ScanThreeAsync();
        Recognizer.Fails = true;

        var refusal = Assert.Throws<BridgeException>(() => Work.Save(Order("Letter") with { Format = SaveFormat.SearchablePdf }, Cancel));

        Assert.Equal(BridgeErrorCodes.TextNotRead, refusal.Code);
        Assert.Empty(Directory.GetFiles(System.Documents));
        Assert.False(DocumentOn().IsSaved);
    }

    [Fact]
    public async Task Says_when_the_folder_is_gone_and_keeps_the_choice()
    {
        await ScanThreeAsync();
        System.Next = Path.Combine(System.Documents, "drive");
        Assert.Equal("drive", (await Work.ChooseFolderAsync(Cancel)).Name);

        var refusal = Assert.Throws<BridgeException>(() => Work.Save(Order("Letter"), Cancel));

        Assert.Equal(BridgeErrorCodes.FolderUnavailable, refusal.Code);
        Assert.False(DocumentOn().IsSaved);
        using var next = StartWork();
        Assert.Equal("drive", next.Folder.Name);
    }

    [Fact]
    public async Task Offers_at_the_next_start_what_was_not_saved()
    {
        await ScanThreeAsync();
        Work.Dispose();

        using var next = StartWork();
        var left = Assert.Single(next.Unfinished().Scans);
        Assert.Equal(("Scan of today", 3), (left.Name, left.PageCount));
        next.Resume(left.Id);

        Assert.Equal(3, next.Of(PageDesk.Scan).State.Document!.Pages.Count);
        Assert.Equal(BridgeErrorCodes.InvalidRequest, Assert.Throws<BridgeException>(() => next.Resume(left.Id)).Code);
    }

    [Fact]
    public async Task Forgets_what_was_saved_and_what_was_only_a_photocopy()
    {
        await ScanThreeAsync();
        await ScanAsync(await AddPrinterAsync("hp"), PageDesk.Copy);
        Work.Save(Order("Letter"), Cancel);
        Work.Dispose();

        using var next = StartWork();

        Assert.Empty(next.Unfinished().Scans);
        Assert.Null(next.Of(PageDesk.Copy).State.Document);
    }

    [Fact]
    public async Task Refuses_what_makes_no_sense()
    {
        await ScanThreeAsync();

        Work.Delete(new(PageDesk.Scan, [999]));
        Assert.Equal(BridgeErrorCodes.InvalidRequest, Assert.Throws<BridgeException>(() => Work.Save(Order("a") with { MaximumBytes = -1 }, Cancel)).Code);
        Assert.Equal(BridgeErrorCodes.PagesGone, Assert.Throws<BridgeException>(() => Work.Undo(PageDesk.Copy)).Code);
        // An unsaved scan is never replaced behind the user's back.
        Assert.Equal(BridgeErrorCodes.InvalidRequest, Assert.Throws<BridgeException>(() => Work.Resume("nothing")).Code);
        Assert.Equal(3, DocumentOn().Pages.Count);
    }

    [Theory]
    [InlineData("Letter.pdf", "Letter")]
    [InlineData("a/b\\c:d", "a b c d")]
    [InlineData("..\\..\\x", ".. .. x")]
    [InlineData("con", "_con")]
    [InlineData("NUL.txt", "_NUL.txt")]
    [InlineData("Bill. . ", "Bill")]
    [InlineData(" .pdf", null)]
    [InlineData("???", null)]
    public void Makes_names_that_Windows_accepts(string typed, string? name) => Assert.Equal(name, FileNames.Clean(typed, ".pdf"));

    [Fact]
    public async Task Does_not_let_the_app_close_on_a_photocopy_that_was_not_printed()
    {
        await ScanAsync(await AddPrinterAsync("scanner"), PageDesk.Copy);
        Assert.Null(Work.TryHold());

        Work.NotePrinted("another");
        var sent = Work.ToPrint(PageDesk.Copy, Cancel).Id;
        Assert.Null(Work.TryHold());
        Work.NotePrinted(sent);
        Work.NotePrinted("another");
        using (var hold = Work.TryHold()) Assert.NotNull(hold);

        // It is not what was printed any more.
        Work.Delete(new(PageDesk.Copy, [DocumentOn(PageDesk.Copy).Pages[0].Id]));
        Assert.Null(Work.TryHold());
    }

    [Fact]
    public async Task Saves_nothing_while_the_app_is_about_to_close()
    {
        await ScanThreeAsync();
        using (Work.TryHold())
        {
            Assert.Null(Work.TryHold());
            Assert.Equal(BridgeErrorCodes.Canceled, Assert.Throws<BridgeException>(() => Work.Save(Order("Letter"), Cancel)).Code);
        }
        Assert.Empty(Directory.GetFiles(System.Documents));
        Work.Save(Order("Letter"), Cancel);
    }

    private static SaveOrder Order(string name) => new(PageDesk.Scan, name, SaveFormat.Pdf, SaveQuality.Original, null);

    private async Task ScanThreeAsync() => Assert.Equal(ScanStage.Done, (await ScanAsync(await AddPrinterAsync("scanner"))).Stage);
}
