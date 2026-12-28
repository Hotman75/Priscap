using PrinterApp.Documents.Tests.Making;
using PrinterApp.Documents.Tests.Tools;

namespace PrinterApp.Documents.Tests;

public sealed class OpeningTests
{
    [Theory]
    [InlineData("form.pdf")]
    [InlineData("exif-1.jpg")]
    [InlineData("gray.png")]
    [InlineData("transparent.webp")]
    [InlineData("200-dpi.bmp")]
    [InlineData("animated.gif")]
    public void The_content_tells_the_format_and_not_the_name(string file)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".txt");
        File.Copy(Fixture.PathOf(file), path);
        try
        {
            using var document = DocumentOpener.Open(path, cancellation: TestContext.Current.CancellationToken);
            Assert.Equal(1, document.PageCount);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_pdf_may_start_with_foreign_bytes()
    {
        using var document = Fixture.Open([.. "some mail header\r\n"u8, .. Fixture.Read("rotated.pdf")]);
        Assert.Equal(4, document.PageCount);
    }

    [Theory]
    [InlineData("empty.pdf", DocumentError.Empty)]
    [InlineData("no-pages.pdf", DocumentError.Empty)]
    [InlineData("truncated.pdf", DocumentError.Damaged)]
    [InlineData("missing.pdf", DocumentError.Unreadable)]
    public void A_file_that_cannot_be_opened_says_why(string file, DocumentError expected) =>
        Assert.Equal(expected, ErrorOf(() => Fixture.Open(file)));

    [Theory]
    [InlineData("just some words")]
    [InlineData("BMW is a brand, and this is a text")]
    [InlineData("II*\0\b\0\0\0\0\0\0\0")]
    [InlineData("\0\0\0\u0018ftypheic\0\0\0\0mif1heic")]
    [InlineData("%!PS-Adobe-3.0")]
    public void Other_formats_are_not_supported(string content) =>
        Assert.Equal(DocumentError.UnsupportedFormat, ErrorOf(() => Fixture.Open(System.Text.Encoding.Latin1.GetBytes(content))));

    [Theory]
    [InlineData(null, DocumentError.PasswordRequired)]
    [InlineData("", DocumentError.PasswordRequired)]
    [InlineData("sesame", DocumentError.WrongPassword)]
    public void A_protected_file_asks_for_its_password(string? password, DocumentError expected) =>
        Assert.Equal(expected, ErrorOf(() => DocumentOpener.Open(Fixture.PathOf("password.pdf"), password, TestContext.Current.CancellationToken)));

    [Fact]
    public void The_password_is_not_in_the_error()
    {
        var error = Assert.Throws<DocumentException>(() => DocumentOpener.Open(Fixture.PathOf("password.pdf"), "do not tell", TestContext.Current.CancellationToken));
        Assert.DoesNotContain("do not tell", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_password_that_is_not_needed_is_ignored()
    {
        using var document = DocumentOpener.Open(Fixture.PathOf("form.pdf"), FixtureSet.Password, TestContext.Current.CancellationToken);
        Assert.Equal(1, document.PageCount);
    }

    [Theory]
    [InlineData("exif-1.jpg")]
    [InlineData("fine-rings.png")]
    [InlineData("transparent.webp")]
    [InlineData("200-dpi.bmp")]
    public void An_image_cut_before_its_end_is_damaged(string file)
    {
        var content = Fixture.Read(file);
        Assert.Equal(DocumentError.Damaged, ErrorOf(() => Fixture.Open(content[..(content.Length * 2 / 3)])));
    }

    [Theory]
    [InlineData(60_000, 60_000, DocumentError.TooLarge)]
    [InlineData(20_000, 6_000, DocumentError.TooLarge)]
    [InlineData(int.MaxValue, int.MaxValue, DocumentError.Damaged)]
    public void Too_many_pixels_are_refused_before_any_memory_is_taken(int width, int height, DocumentError expected)
    {
        var content = PngFile.Write(width, height, 8, PngFile.Gray, [0]);
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(expected, ErrorOf(() => Fixture.Open(content)));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1_000_000);
    }

    [Fact]
    public void A_canceled_opening_closes_the_stream()
    {
        var content = new MemoryStream(Fixture.Read("form.pdf"));
        Assert.ThrowsAny<OperationCanceledException>(() => DocumentOpener.Open(content, cancellation: new CancellationToken(canceled: true)));
        Assert.False(content.CanRead);
    }

    private static DocumentError ErrorOf(Func<IOpenDocument> open) => Assert.Throws<DocumentException>(() => open().Dispose()).Error;
}
