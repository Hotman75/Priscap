using PrinterApp.Documents.Tests.Tools;

namespace PrinterApp.Documents.Tests;

/// <summary>Whatever the file holds, it is drawn or refused with a cause: nothing else may come out.</summary>
public sealed class HostileFileTests
{
    [Fact]
    public void Pages_of_absurd_sizes_are_drawn_or_refused_one_by_one()
    {
        using var document = Fixture.Open("absurd-sizes.pdf");
        Assert.Equal(9, document.PageCount);
        for (var page = 0; page < document.PageCount; page++)
        {
            var image = Sheet.Blank(50, 50);
            try
            {
                var size = document.GetPageSize(page);
                Assert.InRange(size.Width, double.Epsilon, DocumentLimits.PageSide);
                Assert.InRange(size.Height, double.Epsilon, DocumentLimits.PageSide);
                var scale = (float)(50 / Math.Max(size.Width, size.Height));
                document.DrawPage(page, image, System.Numerics.Matrix3x2.CreateScale(scale), image.Whole(), TestContext.Current.CancellationToken);
            }
            catch (DocumentException e)
            {
                Assert.Contains(e.Error, new[] { DocumentError.Damaged, DocumentError.TooLarge });
            }
        }
    }

    [Theory]
    [InlineData("form.pdf")]
    [InlineData("annotations.pdf")]
    [InlineData("transparency.pdf")]
    [InlineData("pictures.pdf")]
    [InlineData("text-embedded.pdf")]
    [InlineData("password.pdf")]
    [InlineData("exif-6.jpg")]
    [InlineData("cmyk.jpg")]
    [InlineData("transparent.png")]
    [InlineData("transparent.webp")]
    [InlineData("200-dpi.bmp")]
    [InlineData("animated.gif")]
    public void Changed_bytes_never_do_worse_than_a_typed_error(string file)
    {
        var original = Fixture.Read(file);
#pragma warning disable CA5394 // The same bytes at each run, so that a failure can be seen again.
        var random = new Random(20);
        for (var attempt = 0; attempt < 300; attempt++)
        {
            var content = original.ToArray();
            for (var i = random.Next(1, 12); i > 0; i--) content[random.Next(content.Length)] = (byte)random.Next(256);
            if (attempt % 5 == 0) content = content[..random.Next(content.Length)];
#pragma warning restore CA5394
            TryToDraw(content);
        }
    }

    private static void TryToDraw(byte[] content)
    {
        try
        {
            using var document = Fixture.Open(content);
            for (var page = 0; page < Math.Min(3, document.PageCount); page++)
            {
                var size = document.GetPageSize(page);
                var image = Sheet.Blank(60, 60);
                document.DrawPage(page, image, System.Numerics.Matrix3x2.CreateScale((float)(60 / Math.Max(size.Width, size.Height))), image.Whole(), TestContext.Current.CancellationToken);
            }
        }
        catch (DocumentException)
        {
        }
    }
}
