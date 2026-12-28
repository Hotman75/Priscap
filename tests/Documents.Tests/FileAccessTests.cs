using PrinterApp.Documents.Tests.Tools;

namespace PrinterApp.Documents.Tests;

public sealed class FileAccessTests
{
    [Theory]
    [InlineData("rotated.pdf")]
    [InlineData("gray.png")]
    public void An_open_file_can_be_renamed_and_deleted(string file)
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        File.Copy(Fixture.PathOf(file), path);
        using var document = DocumentOpener.Open(path, cancellation: TestContext.Current.CancellationToken);
        File.Move(path, path + ".moved");
        document.Draw(0, 72);
        File.Delete(path + ".moved");
    }

    [Fact]
    public void Closing_the_document_closes_the_stream()
    {
        var content = new MemoryStream(Fixture.Read("rotated.pdf"));
        var document = DocumentOpener.Open(content, cancellation: TestContext.Current.CancellationToken);
        document.Draw(1, 72);
        Assert.True(content.CanRead);
        document.Dispose();
        Assert.False(content.CanRead);
    }

    [Theory]
    [InlineData("rotated.pdf")]
    [InlineData("gray.png")]
    public void A_disk_that_fails_is_told(string file)
    {
        using var content = new FailingStream(Fixture.Read(file)) { Fails = true };
        Assert.Equal(DocumentError.Unreadable, Assert.Throws<DocumentException>(() => DocumentOpener.Open(content, cancellation: TestContext.Current.CancellationToken)).Error);
    }

    [Fact]
    public void A_disk_that_fails_later_is_told_instead_of_drawing_an_incomplete_page()
    {
        var content = new FailingStream(Fixture.Read("rotated.pdf"));
        using var document = DocumentOpener.Open(content, cancellation: TestContext.Current.CancellationToken);
        content.Fails = true;
        Assert.Equal(DocumentError.Unreadable, Assert.Throws<DocumentException>(() => document.Draw(3, 72)).Error);
    }

    private sealed class FailingStream(byte[] content) : MemoryStream(content)
    {
        public bool Fails { get; set; }

        public override int Read(byte[] buffer, int offset, int count) =>
            Fails ? throw new IOException("The disk is gone.") : base.Read(buffer, offset, count);
    }
}
