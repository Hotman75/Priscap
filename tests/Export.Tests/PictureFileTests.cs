using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Editing;
using PrinterApp.Editing.Tests.Tools;
using PrinterApp.Export.Tests.Tools;
using PrinterApp.Imaging;

namespace PrinterApp.Export.Tests;

public sealed class PictureFileTests : ExportTest
{
    [Fact]
    public void A_scan_is_given_back_as_it_came()
    {
        using var work = Scan(3);
        using var document = work.Open();
        Assert.Equal(Samples.Page(2), Jpeg(document, 1));
    }

    [Fact]
    public void A_photo_loses_what_follows_it()
    {
        using var work = Store().Create("Photo");
        work.Add(new MemoryStream([.. Samples.Page(1), .. "hidden video"u8]), cancellation: Token);
        using var document = work.Open();
        Assert.Equal(Samples.Page(1), Jpeg(document));
    }

    [Theory]
    [InlineData("text-embedded.pdf", 300)]
    [InlineData("gray.png", null)]
    public void A_png_is_the_page_without_loss(string name, int? resolution)
    {
        using var document = OpenFixture(name);
        var file = new MemoryStream();
        PictureExporter.WritePng(document, 0, file, Token);
        using var copy = Reopen(file.ToArray());
        Assert.Equal(document.GetPageSize(0).Width, copy.GetPageSize(0).Width, 0.3);
        var dpi = resolution ?? document.GetResolution(0)!.Value;
        Assert.InRange(Distance(document.Draw(0, dpi), copy.Draw(0, dpi)), 0, 1);
    }

    [Fact]
    public void A_png_has_exactly_the_pixels_of_the_picture()
    {
        // 2480 pixels at 118 per centimeter: 299.72 per inch.
        var image = PixelImage.Create(2480, 100, PixelFormat.Gray8);
        new Random(3).NextBytes(image.Pixels.Span);
        var source = new MemoryStream();
        PngEncoder.Encode(image, 299.72, source);
        using var document = Reopen(source.ToArray());
        var file = new MemoryStream();
        PictureExporter.WritePng(document, 0, file, Token);
        using var bitmap = SkiaSharp.SKBitmap.Decode(file.ToArray());
        Assert.Equal((2480, 100), (bitmap.Width, bitmap.Height));
        for (var x = 0; x < 2480; x += 7) Assert.Equal(image.Line(50)[x], bitmap.GetPixel(x, 50).Red);
    }

    [Fact]
    public void A_photo_that_tells_nothing_of_its_size_is_not_compressed_again()
    {
        var page = Samples.Page(1);
        // Without its first block, of 18 bytes.
        byte[] bare = [.. page.AsSpan(0, 2), .. page.AsSpan(20)];
        using var document = Reopen(bare);
        var file = Jpeg(document);
        Assert.Equal(bare[2..], file[20..]);
        using var copy = Reopen(file);
        Assert.Equal(document.GetPageSize(0), copy.GetPageSize(0));
    }

    [Fact]
    public void A_very_large_picture_keeps_its_size_on_paper()
    {
        var image = PixelImage.Create(12000, 9000, PixelFormat.Gray8);
        image.Pixels.Span.Fill(200);
        var source = new MemoryStream();
        JpegEncoder.Encode(image, new(600, 50), source);
        using var document = Reopen(source.ToArray());
        using var copy = Reopen(Jpeg(document));
        Assert.Equal(new Documents.PageSize(1440, 1080), copy.GetPageSize(0));
    }

    [Fact]
    public void A_turned_page_is_turned_in_its_picture()
    {
        using var work = Scan(1);
        work.Turn(Set(1), 1);
        using var document = work.Open();
        using var jpeg = Reopen(Jpeg(document));
        Assert.Equal("BRkG", Corners(jpeg));
        Assert.Equal(document.GetPageSize(0), jpeg.GetPageSize(0));
    }
}
