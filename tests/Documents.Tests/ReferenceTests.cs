using System.Numerics;
using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Imaging;

namespace PrinterApp.Documents.Tests;

/// <summary>Every kind of content, against drawings that were looked at one by one.</summary>
public sealed class ReferenceTests
{
    [Theory]
    [InlineData("text-embedded.pdf", 1, 96)]
    [InlineData("rotated.pdf", 4, 72)]
    [InlineData("crop-box.pdf", 2, 72)]
    [InlineData("mixed-sizes.pdf", 4, 18)]
    [InlineData("transparency.pdf", 1, 96)]
    [InlineData("fine-lines.pdf", 1, 96)]
    [InlineData("cmyk.pdf", 1, 72)]
    [InlineData("pictures.pdf", 1, 96)]
    [InlineData("form.pdf", 1, 96)]
    [InlineData("annotations.pdf", 1, 96)]
    [InlineData("layers.pdf", 1, 36)]
    [InlineData("hidden-layer.pdf", 2, 36)]
    [InlineData("exif-1.jpg", 1, 96)]
    [InlineData("exif-2.jpg", 1, 96)]
    [InlineData("exif-3.jpg", 1, 96)]
    [InlineData("exif-4.jpg", 1, 96)]
    [InlineData("exif-5.jpg", 1, 96)]
    [InlineData("exif-6.jpg", 1, 96)]
    [InlineData("exif-7.jpg", 1, 96)]
    [InlineData("exif-8.jpg", 1, 96)]
    [InlineData("cmyk.jpg", 1, 600)]
    [InlineData("transparent.png", 1, 96)]
    [InlineData("16-bits.png", 1, 150)]
    [InlineData("gray.png", 1, 96)]
    [InlineData("one-pixel.png", 1, 2400)]
    [InlineData("very-long.png", 1, 75)]
    [InlineData("fine-rings.png", 1, 110)]
    [InlineData("transparent.webp", 1, 300)]
    [InlineData("200-dpi.bmp", 1, 400)]
    [InlineData("animated.gif", 1, 600)]
    public void Pages_look_as_expected(string file, int pages, int dpi)
    {
        using var document = Fixture.Open(file);
        Assert.Equal(pages, document.PageCount);
        for (var page = 0; page < pages; page++)
            Reference.Check(document.Draw(page, dpi), $"{file}-{page + 1}");
    }

    [Fact]
    public void A_protected_document_looks_like_the_same_without_protection()
    {
        using var document = Fixture.Open("password.pdf");
        Reference.Check(document.Draw(0, 96), "text-embedded.pdf-1");
    }

    [Theory]
    [InlineData("text-embedded.pdf")]
    [InlineData("cmyk.pdf")]
    [InlineData("exif-6.jpg")]
    public void Gray_is_the_luminance_of_the_colors(string file)
    {
        using var document = Fixture.Open(file);
        Reference.Check(document.Draw(0, 96, PixelFormat.Gray8), $"{file}-gray");
    }

    [Theory]
    [InlineData("rotated.pdf")]
    [InlineData("form.pdf")]
    [InlineData("exif-6.jpg")]
    [InlineData("fine-rings.png")]
    public void A_page_can_be_turned_by_any_angle(string file)
    {
        using var document = Fixture.Open(file);
        var size = document.GetPageSize(0);
        var image = Sheet.Blank(200, 200);
        var scale = (float)(130 / Math.Max(size.Width, size.Height));
        var matrix = Matrix3x2.CreateTranslation((float)-size.Width / 2, (float)-size.Height / 2)
            * Matrix3x2.CreateScale(scale) * Matrix3x2.CreateRotation(MathF.PI / 9) * Matrix3x2.CreateTranslation(100, 100);
        document.DrawPage(0, image, matrix, image.Whole(), TestContext.Current.CancellationToken);
        Reference.Check(image, $"{file}-slanted");
    }

    [Fact]
    public void Two_pages_fit_on_one_sheet()
    {
        using var document = Fixture.Open("mixed-sizes.pdf");
        var sheet = Sheet.Blank(240, 170);
        // An upright page as it is on the left, and a lying page turned upright on the right.
        document.DrawPage(0, sheet, Matrix3x2.CreateScale(0.2f), sheet.Whole(), TestContext.Current.CancellationToken);
        document.DrawPage(1, sheet, Matrix3x2.CreateScale(0.19f) * Matrix3x2.CreateRotation(MathF.PI / 2) * Matrix3x2.CreateTranslation(236, 5), sheet.Whole(), TestContext.Current.CancellationToken);
        Reference.Check(sheet, "two-pages");
    }
}
