using System.Numerics;
using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Imaging;

namespace PrinterApp.Documents.Tests;

public sealed class ClipTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("fine-rings.png", 0)]
    [InlineData("exif-7.jpg", 0)]
    [InlineData("fine-rings.png", 0.3f)]
    public void Strips_of_an_image_put_together_give_the_whole_page(string file, float angle)
    {
        var (whole, strips) = DrawBothWays(file, angle);
        Sheet.AssertSame(whole, strips);
    }

    /// <summary>PDFium rounds the coverage of slanted edges from the origin of the strip: a few pixels change a little.</summary>
    [Theory]
    [InlineData("form.pdf", 0)]
    [InlineData("transparency.pdf", 0)]
    [InlineData("pictures.pdf", 0)]
    [InlineData("text-embedded.pdf", 0.3f)]
    public void Strips_of_a_pdf_put_together_cannot_be_told_from_the_whole_page(string file, float angle)
    {
        var (whole, strips) = DrawBothWays(file, angle);
        var differences = whole.Pixels.ToArray().Zip(strips.Pixels.ToArray(), (a, b) => Math.Abs(a - b)).Where(d => d > 0).ToArray();
        Assert.InRange(differences.Length, 0, whole.Pixels.Length / 500);
        Assert.InRange(differences.DefaultIfEmpty().Max(), 0, 12);
    }

    private static (PixelImage Whole, PixelImage Strips) DrawBothWays(string file, float angle)
    {
        using var document = Fixture.Open(file);
        var size = document.GetPageSize(0);
        var matrix = Matrix3x2.CreateScale((float)(300 / Math.Max(size.Width, size.Height))) * Matrix3x2.CreateRotation(angle, new(150, 150));
        var whole = Sheet.Blank(300, 300);
        document.DrawPage(0, whole, matrix, whole.Whole(), Token);
        var strips = Sheet.Blank(300, 300);
        for (var y = 0; y < 300; y += 37) document.DrawPage(0, strips, matrix, new(0, y, 300, 37), Token);
        return (whole, strips);
    }

    [Theory]
    [InlineData("rotated.pdf")]
    [InlineData("exif-3.jpg")]
    public void Nothing_is_drawn_outside_of_the_clip(string file)
    {
        using var document = Fixture.Open(file);
        var image = Sheet.Blank(200, 100);
        image.Pixels.Span.Fill(77);
        document.DrawPage(0, image, Matrix3x2.CreateScale(3), new(20, 0, 60, 30), Token);
        var changed = 0;
        for (var y = 0; y < 100; y++)
            for (var x = 0; x < 200; x++)
            {
                if (image.At(x, y) == (77, 77, 77)) continue;
                changed++;
                Assert.True(x is >= 20 and < 80 && y < 30, $"Pixel {x}, {y} was changed.");
            }
        Assert.True(changed > 0);
    }

    [Theory]
    [InlineData("rotated.pdf")]
    [InlineData("exif-3.jpg")]
    public void A_clip_larger_than_the_target_or_outside_of_it_is_harmless(string file)
    {
        using var document = Fixture.Open(file);
        var image = Sheet.Blank(20, 20);
        document.DrawPage(0, image, Matrix3x2.Identity, new(-50, -50, int.MaxValue, int.MaxValue), Token);
        var before = image.Pixels.ToArray();
        document.DrawPage(0, image, Matrix3x2.Identity, new(20, 20, 10, 10), Token);
        document.DrawPage(0, image, Matrix3x2.Identity, new(5, 5, 0, -3), Token);
        document.DrawPage(0, image, Matrix3x2.CreateTranslation(1000, 1000), image.Whole(), Token);
        document.DrawPage(0, image, new Matrix3x2(0, 0, 0, 0, 5, 5), image.Whole(), Token);
        document.DrawPage(0, image, new Matrix3x2(float.NaN, 0, 0, 1, 0, 0), image.Whole(), Token);
        Assert.Equal(before, image.Pixels.ToArray());
    }

    /// <summary>Beyond 16 million pixels a page is drawn in several bands: the seams must not be seen.</summary>
    [Fact]
    public void A_page_larger_than_one_band_has_no_seam()
    {
        using var document = Fixture.Open("text-embedded.pdf");
        var size = document.GetPageSize(0);
        var scale = (float)(5800 / size.Width);
        var whole = Sheet.Blank(5800, (int)(size.Height * scale), PixelFormat.Gray8);
        Assert.True(whole.Width * whole.Height > 16_000_000);
        document.DrawPage(0, whole, Matrix3x2.CreateScale(scale), whole.Whole(), Token);
        var seam = 16_000_000 / 5800;
        var around = Sheet.Blank(5800, whole.Height, PixelFormat.Gray8);
        document.DrawPage(0, around, Matrix3x2.CreateScale(scale), new(0, seam - 100, 5800, 200), Token);
        for (var y = seam - 100; y < Math.Min(whole.Height, seam + 100); y++) Assert.True(whole.Line(y).SequenceEqual(around.Line(y)), $"Line {y} differs.");
    }
}
