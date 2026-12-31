using System.Text;
using PrinterApp.App.Documents;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Documents.Tests.Making;

namespace PrinterApp.App.Tests;

/// <summary>The pictures that only the system can read, with a system that answers what the test wants.</summary>
public sealed class SystemPictureTests : PrintTest
{
    private static readonly byte[] Heic = [0, 0, 0, 24, .. "ftypheic"u8, 0, 0, 0, 0];
    private static readonly byte[] Tiff = [.. "II*\0"u8, 8, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    private string[] Copies => Directory.Exists(CopiesPath) ? Directory.GetFiles(CopiesPath, "*", SearchOption.AllDirectories) : [];

    [Fact]
    public async Task A_photo_of_a_phone_opens_whatever_its_name_says()
    {
        Converter.Result = ImageDocuments.Photo(300, 200);
        var document = await OpenAsync("IMG_0001.jpg", Heic);
        Assert.Equal(("IMG_0001.jpg", 1), (document.Name, document.PageCount));
        Assert.Single(Copies);

        Documents.Close(document.Id);
        Assert.Empty(Copies);
    }

    [Fact]
    public async Task Every_page_of_a_tiff_opens_with_its_own_size()
    {
        Converter.Pages = [ImageDocuments.Gray(), ImageDocuments.FineRings(), ImageDocuments.Gray()];
        var document = await OpenAsync("Fax.tif", Tiff);
        Assert.Equal(3, document.PageCount);
        using (var loan = Documents.Shelf.Borrow(document.Id))
        {
            Assert.Equal(48, loan.Document.GetPageSize(0).Width, 1);
            Assert.Equal(512 / 300.0 * 72, loan.Document.GetPageSize(1).Width, 1);
            Assert.Equal(300, loan.Document.GetResolution(1)!.Value, 1);
        }
        Documents.Close(document.Id);
        Assert.Empty(Copies);
    }

    [Fact]
    public async Task A_tiff_can_be_printed_with_other_documents()
    {
        Converter.Pages = [ImageDocuments.Gray(), ImageDocuments.Gray()];
        var fax = await OpenAsync("Fax.tif", Tiff);
        var pages = await OpenPagesAsync();
        Assert.Equal(6, Documents.Join([fax.Id, pages.Id], Cancel).PageCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_picture_that_the_system_cannot_read_says_what_to_do(bool isPhoto)
    {
        Assert.Equal(BridgeErrorCodes.PictureNotRead, await RefusalAsync(isPhoto ? Heic : Tiff));
        Assert.Empty(Copies);
    }

    [Fact]
    public async Task Nothing_is_left_of_a_tiff_with_a_damaged_page()
    {
        Converter.Pages = [ImageDocuments.Gray(), Encoding.ASCII.GetBytes("not a picture")];
        Assert.Equal(BridgeErrorCodes.DocumentUnsupported, await RefusalAsync(Tiff));
        Assert.Empty(Copies);
    }

    [Fact]
    public async Task A_tiff_without_end_is_refused()
    {
        Converter.Pages = [.. Enumerable.Repeat(ImageDocuments.OnePixel(), SystemPictureOpener.MostPages + 1)];
        Assert.Equal(BridgeErrorCodes.DocumentTooLarge, await RefusalAsync(Tiff));
        Assert.Empty(Copies);
    }

    [Fact]
    public async Task Any_other_file_is_still_unsupported()
    {
        Converter.Result = ImageDocuments.Gray();
        Assert.Equal(BridgeErrorCodes.DocumentUnsupported, await RefusalAsync(Encoding.ASCII.GetBytes("PK, some other kind of file")));
        Assert.Equal(BridgeErrorCodes.DocumentUnsupported, await RefusalAsync("II"u8.ToArray()));
    }

    private async Task<string> RefusalAsync(byte[] content)
    {
        Picker.Next = Save("File.bin", content);
        return (await Assert.ThrowsAsync<BridgeException>(() => Documents.ChooseAsync(Cancel))).Code;
    }
}
