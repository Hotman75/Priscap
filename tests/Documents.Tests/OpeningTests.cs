using PrinterApp.Documents.Images;
using PrinterApp.Documents.Tests.Making;
using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Imaging;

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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tells_whether_a_pdf_is_signed(bool isSigned)
    {
        var pdf = new PdfBuilder();
        var signature = pdf.Add("<< /Type /Sig /Filter /Adobe.PPKLite /SubFilter /adbe.pkcs7.detached /ByteRange [0 1 2 3] /Contents <00> >>");
        var field = pdf.Add($"<< /Type /Annot /Subtype /Widget /FT /Sig /T (s) /Rect [0 0 0 0] {(isSigned ? $"/V {signature} 0 R" : "")} >>");
        pdf.Catalog = $"/AcroForm << /SigFlags 3 /Fields [{field} 0 R] >>";
        pdf.AddPage($"/MediaBox [0 0 200 120] /Annots [{field} 0 R]", "");

        using var document = Fixture.Open(pdf.Build());

        Assert.Equal(isSigned, document.IsSigned);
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
    [InlineData("fine-rings.png")]
    [InlineData("transparent.webp")]
    [InlineData("200-dpi.bmp")]
    public void An_image_cut_before_its_end_is_damaged(string file)
    {
        var content = Fixture.Read(file);
        Assert.Equal(DocumentError.Damaged, ErrorOf(() => Fixture.Open(content[..(content.Length * 2 / 3)])));
    }

    [Fact]
    public void A_jpeg_cut_before_its_end_keeps_its_top_and_ends_in_white()
    {
        var content = Fixture.Read("exif-1.jpg");
        using var whole = Fixture.Open(content);
        var scan = content.AsSpan().LastIndexOf([(byte)0xFF, (byte)0xDA]);
        using var cut = Fixture.Open(content[..(scan + (content.Length - scan) * 2 / 3)]);
        Assert.False(whole.IsIncomplete(0));
        Assert.True(cut.IsIncomplete(0));
        Assert.Equal(whole.GetPageSize(0), cut.GetPageSize(0));
        PixelImage before = whole.Draw(0, 72), after = cut.Draw(0, 72);
        Assert.True(before.Line(2).SequenceEqual(after.Line(2)));
        Assert.True(after.Line(after.Height - 2).IndexOfAnyExcept(byte.MaxValue) < 0);
        // It can only be drawn: the file itself is not worth copying into another one.
        Assert.Null(((ImageDocument)cut).ReadJpeg());
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 3)]
    [InlineData(9, 10)]
    public void A_progressive_jpeg_cut_before_its_end_is_said_to_be_incomplete(int part, int of)
    {
        var content = Fixture.Read("progressive.jpg");
        using var cut = Fixture.Open(content[..(content.Length * part / of)]);
        Assert.True(cut.IsIncomplete(0));
        var line = cut.Draw(0, 72).Line(2);
        Assert.True(line.IndexOfAnyExcept(byte.MaxValue) >= 0);
    }

    [Fact]
    public void A_whole_progressive_jpeg_is_not_said_to_be_incomplete()
    {
        using var whole = Fixture.Open(Fixture.Read("progressive.jpg"));
        Assert.False(whole.IsIncomplete(0));
    }

    /// <summary>Nothing can be drawn yet: refused, rather than printed as a black or an empty page.</summary>
    [Fact]
    public void A_progressive_jpeg_cut_in_its_first_pass_is_damaged() =>
        Assert.Equal(DocumentError.Damaged, Assert.Throws<DocumentException>(() => Fixture.Open(Fixture.Read("progressive.jpg")[..600])).Error);

    [Fact]
    public void A_jpeg_cut_before_its_first_line_is_damaged()
    {
        var content = Fixture.Read("exif-1.jpg");
        var scan = content.AsSpan().LastIndexOf([(byte)0xFF, (byte)0xDA]);
        Assert.Equal(DocumentError.Damaged, ErrorOf(() => Fixture.Open(content[..(scan + 16)])));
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
