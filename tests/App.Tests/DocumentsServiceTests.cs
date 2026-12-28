using System.Numerics;
using PrinterApp.App.Documents;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents;
using PrinterApp.Documents.Tests.Making;
using PrinterApp.Imaging;

namespace PrinterApp.App.Tests;

public sealed class DocumentsServiceTests : PrintTest
{
    [Fact]
    public async Task A_file_opened_for_nobody_does_not_stay_open()
    {
        using var closing = new DocumentShelf();
        closing.Dispose();
        var document = new Leftover();
        Assert.Equal(BridgeErrorCodes.Canceled, Assert.Throws<BridgeException>(() => closing.Add("Late.pdf", document)).Code);
        Assert.True(document.IsClosed);

        Picker.Next = Save("Pages.pdf", PageDocuments.MixedSizes());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Documents.ChooseAsync(new CancellationToken(true)));
        // Windows refuses to delete a file that is still held.
        File.Delete(Picker.Next);
    }

    [Fact]
    public async Task Choosing_nothing_is_not_an_error() =>
        Assert.Equal(DocumentChoiceStatus.Canceled, (await Documents.ChooseAsync(Cancel)).Status);

    [Fact]
    public async Task The_interface_learns_the_name_and_the_pages_but_not_the_folder()
    {
        var document = await OpenPagesAsync();
        Assert.Equal(("Pages.pdf", 4), (document.Name, document.PageCount));
    }

    [Fact]
    public async Task A_dropped_file_is_opened_once()
    {
        Documents.Drop("token", [Save("Pages.pdf", PageDocuments.MixedSizes())]);
        Assert.Equal(DocumentChoiceStatus.Opened, (await Documents.OpenDroppedAsync("token", Cancel)).Status);

        var error = await Assert.ThrowsAsync<BridgeException>(() => Documents.OpenDroppedAsync("token", Cancel));
        Assert.Equal(BridgeErrorCodes.DocumentUnreadable, error.Code);
    }

    [Fact]
    public async Task A_locked_file_asks_for_its_password_until_it_is_right()
    {
        Picker.Next = Save("Locked.pdf", TextDocuments.EmbeddedFont("secret"));
        var locked = await Documents.ChooseAsync(Cancel);
        Assert.Equal((DocumentChoiceStatus.Locked, "Locked.pdf"), (locked.Status, locked.Name));

        var wrong = await Assert.ThrowsAsync<BridgeException>(() => Documents.UnlockAsync(locked.LockedId!, "other", Cancel));
        Assert.Equal(BridgeErrorCodes.WrongPassword, wrong.Code);

        var opened = await Documents.UnlockAsync(locked.LockedId!, "secret", Cancel);
        Assert.Equal((DocumentChoiceStatus.Opened, 1), (opened.Status, opened.Document!.PageCount));
    }

    [Theory]
    [InlineData("Notes.txt", "Hello", BridgeErrorCodes.DocumentUnsupported)]
    [InlineData("Broken.pdf", "%PDF-1.7\nnothing", BridgeErrorCodes.DocumentDamaged)]
    public async Task A_file_that_cannot_be_opened_says_why_without_its_folder(string name, string content, string code)
    {
        Picker.Next = Save(name, System.Text.Encoding.ASCII.GetBytes(content));
        var error = await Assert.ThrowsAsync<BridgeException>(() => Documents.ChooseAsync(Cancel));
        Assert.Equal(code, error.Code);
        Assert.DoesNotContain(Path.GetDirectoryName(Picker.Next)!, error.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Everything_is_closed_when_the_interface_starts_again()
    {
        var document = await OpenPagesAsync();
        Documents.CloseAll();
        Assert.Equal(BridgeErrorCodes.DocumentGone, Assert.Throws<BridgeException>(() => Documents.Shelf.Borrow(document.Id)).Code);
    }

    private sealed class Leftover : IOpenDocument
    {
        public bool IsClosed { get; private set; }

        public int PageCount => 1;

        public PageSize GetPageSize(int pageIndex) => new(595, 842);

        public void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default) => throw new NotSupportedException();

        public void Dispose() => IsClosed = true;
    }
}
