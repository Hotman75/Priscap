using PrinterApp.Documents;
using PrinterApp.Documents.Pdf.Writing;
using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Editing.Tests.Tools;
using PrinterApp.Export.Tests.Tools;

namespace PrinterApp.Export.Tests;

public sealed class OutputTests : ExportTest
{
    [Fact]
    public void An_error_of_the_disk_is_told_and_the_document_still_works()
    {
        using var work = Scan(2);
        using var document = work.Open();
        var error = Assert.Throws<IOException>(() => PdfExporter.Write(document, new(), new FullDisk(), Token));
        Assert.Equal("Full.", error.Message);
        using var copy = Reopen(Pdf(document));
        Assert.Equal(2, copy.PageCount);
    }

    [Fact]
    public void An_export_can_be_cancelled()
    {
        using var work = Scan(2);
        using var document = work.Open();
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => PdfExporter.Write(document, new(), new MemoryStream(), source.Token));
    }

    [Fact]
    public async Task Several_exports_can_run_at_once()
    {
        using var work = Scan(3);
        using var document = work.Open();
        var files = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(() => Pdf(document), Token)));
        foreach (var file in files)
        {
            using var copy = Reopen(file);
            Assert.Equal(3, copy.PageCount);
        }
    }

    [Fact]
    public async Task A_slow_output_does_not_hold_the_other_documents()
    {
        using var work = Scan(2);
        using var document = work.Open();
        using var output = new SlowOutput();
        var export = Task.Run(() => PdfExporter.Write(document, new(), output, Token), Token);
        Assert.True(output.Started.Wait(TimeSpan.FromSeconds(30), Token));
        // The output goes on only once this page is drawn.
        await Task.Run(() =>
        {
            using var other = OpenFixture("text-embedded.pdf");
            _ = other.Draw(0, 72);
        }, Token).WaitAsync(TimeSpan.FromSeconds(30), Token);
        output.GoOn.Set();
        Assert.True((await export).Fits);
    }

    [Fact]
    public void What_is_not_a_picture_is_refused()
    {
        var error = Assert.Throws<DocumentException>(() => PdfWriter.Write([new PicturePage(new(100, 100), "not a jpeg"u8.ToArray())], new MemoryStream(), Token));
        Assert.Equal((DocumentError.Damaged, 0), (error.Error, error.PageIndex));
    }

    private sealed class SlowOutput : MemoryStream
    {
        public ManualResetEventSlim Started { get; } = new();
        public ManualResetEventSlim GoOn { get; } = new();

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Started.Set();
            GoOn.Wait(TimeSpan.FromSeconds(60));
            base.Write(buffer);
        }
    }

    private sealed class FullDisk : MemoryStream
    {
        public override void Write(ReadOnlySpan<byte> buffer) => throw new IOException("Full.");
        public override void Write(byte[] buffer, int offset, int count) => throw new IOException("Full.");
    }
}
