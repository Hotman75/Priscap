using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Editing;
using PrinterApp.Editing.Pages;
using PrinterApp.Editing.Tests.Tools;
using PrinterApp.Export.Tests.Tools;

namespace PrinterApp.Export.Tests;

public sealed class PicturePageTests : ExportTest
{
    [Fact]
    public void The_pixels_of_a_scan_are_not_compressed_again()
    {
        using var work = Scan(2);
        using var document = work.Open();
        var pdf = Pdf(document, new(), out var result);
        Assert.Equal(0, result.PagesDrawn);
        // From the first table to the end, the file is the one that came from the scanner.
        var scan = Samples.Page(2);
        var tables = scan.AsSpan().IndexOf(new byte[] { 0xFF, 0xDB });
        Assert.True(pdf.AsSpan().IndexOf(scan.AsSpan(tables)) > 0);
    }

    [Theory]
    [InlineData(0, "RGBk")]
    [InlineData(1, "BRkG")]
    [InlineData(2, "kBGR")]
    [InlineData(3, "GkRB")]
    public void A_turned_scan_is_turned_in_the_file(int turns, string corners)
    {
        using var work = Scan(1);
        work.Turn(Set(1), turns);
        using var document = work.Open();
        Assert.Equal(corners, Corners(document));
        using var copy = Reopen(Pdf(document, new(), out var result));
        Assert.Equal(corners, Corners(copy));
        Assert.Equal(document.GetPageSize(0), copy.GetPageSize(0));
        Assert.Equal(0, result.PagesDrawn);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void A_photo_is_seen_as_its_camera_was_held(int orientation)
    {
        using var work = Import($"exif-{orientation}.jpg");
        work.Turn(Set(1), 1);
        using var document = work.Open();
        var pdf = Pdf(document, new(), out var result);
        Assert.Equal(0, result.PagesDrawn);
        Assert.False(Contains(pdf, "Exif"));
        using var copy = Reopen(pdf);
        Assert.Equal(document.GetPageSize(0).Width, copy.GetPageSize(0).Width, 0.01);
        Assert.InRange(Distance(document.Draw(0, 150), copy.Draw(0, 150)), 0, 4);

        var jpeg = Jpeg(document);
        Assert.False(Contains(jpeg, "Exif"));
        using var picture = Reopen(jpeg);
        Assert.InRange(Distance(document.Draw(0, 150), picture.Draw(0, 150)), 0, 4);
    }

    [Fact]
    public void What_was_cropped_out_of_a_scan_is_not_in_the_file()
    {
        using var work = Scan(1);
        work.Crop(Set(1), new CropBox(0, 0, 0.5, 0.5));
        using var document = work.Open();
        var pdf = Pdf(document, new(), out var result);
        Assert.Equal(1, result.PagesDrawn);
        using var copy = Reopen(pdf);
        Assert.Equal("RRRR", Corners(copy));
        Assert.Equal(new Documents.PageSize(100, 150), copy.GetPageSize(0));
    }

    [Fact]
    public void A_straightened_page_is_drawn()
    {
        using var work = Scan(1);
        work.Straighten(Set(1), 5);
        using var document = work.Open();
        using var copy = Reopen(Pdf(document, new(), out var result));
        Assert.Equal(1, result.PagesDrawn);
        Assert.InRange(Distance(document.Draw(0, 144), copy.Draw(0, 144)), 0, 3);
    }

    [Theory]
    [InlineData("cmyk.jpg")]
    [InlineData("adobe-rgb.png")]
    [InlineData("gray.png")]
    [InlineData("transparent.png")]
    public void Other_pictures_keep_their_colors(string name)
    {
        using var work = Import(name);
        using var document = work.Open();
        using var pdf = Reopen(Pdf(document));
        using var jpeg = Reopen(Jpeg(document));
        // These pictures are tiny, and all of sharp edges.
        var expected = document.Draw(0, 150);
        Assert.InRange(Distance(expected, pdf.Draw(0, 150)), 0, 8);
        Assert.InRange(Distance(expected, jpeg.Draw(0, 150)), 0, 8);
    }
}
