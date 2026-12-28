using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using PrinterApp.Documents.Tests.Making;
using PrinterApp.Documents.Tests.Tools;

namespace PrinterApp.Documents.Tests;

public sealed class LifetimeTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Threads_drawing_together_get_the_same_pixels_as_alone()
    {
        string[] files = ["form.pdf", "transparency.pdf", "rotated.pdf", "fine-rings.png", "exif-6.jpg"];
        var documents = files.Select(Fixture.Open).ToArray();
        var expected = documents.Select(d => d.Draw(0, 150)).ToArray();
        await Parallel.ForAsync(0, 200, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = Token }, (i, _) =>
        {
            var n = i % files.Length;
            if (i % 4 == 0)
            {
                using var other = Fixture.Open(files[n]);
                Sheet.AssertSame(expected[n], other.Draw(0, 150));
            }
            else
            {
                Sheet.AssertSame(expected[n], documents[n].Draw(0, 150));
            }
            return ValueTask.CompletedTask;
        });
        foreach (var document in documents) document.Dispose();
    }

    [Theory]
    [InlineData("rotated.pdf")]
    [InlineData("fine-rings.png")]
    public async Task Closing_during_a_drawing_neither_breaks_it_nor_the_next_document(string file)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var document = Fixture.Open(file);
            using var started = new SemaphoreSlim(0);
            var drawings = Enumerable.Range(0, 4).Select(worker => Task.Run(() =>
            {
                started.Release();
                try
                {
                    for (var i = 0; ; i++) document.Draw((i + worker) % document.PageCount, 150);
                }
                catch (ObjectDisposedException)
                {
                }
            }, Token)).ToArray();
            for (var i = 0; i < drawings.Length; i++) await started.WaitAsync(Token);
            await Task.Delay(attempt, Token);
            document.Dispose();
            await Task.WhenAll(drawings).WaitAsync(TimeSpan.FromSeconds(30), Token);
        }
        using var next = Fixture.Open(file);
        next.Draw(0, 72);
    }

    [Theory]
    [InlineData("rotated.pdf")]
    [InlineData("gray.png")]
    public void A_closed_document_refuses_to_draw_and_can_be_closed_twice(string file)
    {
        var document = Fixture.Open(file);
        document.Draw(0, 72);
        document.Dispose();
        document.Dispose();
        var image = Sheet.Blank(10, 10);
        Assert.Throws<ObjectDisposedException>(() => document.GetPageSize(0));
        Assert.Throws<ObjectDisposedException>(() => document.DrawPage(0, image, Matrix3x2.Identity, image.Whole(), Token));
    }

    [Theory]
    [InlineData("rotated.pdf")]
    [InlineData("gray.png")]
    public void A_canceled_drawing_stops(string file)
    {
        using var document = Fixture.Open(file);
        var image = Sheet.Blank(10, 10);
        Assert.ThrowsAny<OperationCanceledException>(() => document.DrawPage(0, image, Matrix3x2.Identity, image.Whole(), new CancellationToken(canceled: true)));
    }

    /// <summary>A map or a drawing of an architect: hundreds of thousands of lines on one page.</summary>
    [Fact]
    public async Task A_heavy_page_can_be_canceled_and_does_not_hold_the_other_documents()
    {
        var lines = new StringBuilder("0.2 w\n");
        for (var i = 0; i < 100_000; i++) lines.Append(CultureInfo.InvariantCulture, $"{i % 595} 0 m {i * 7 % 595} 842 l S\n");
        var builder = new PdfBuilder();
        builder.AddPage("/MediaBox [0 0 595 842]", lines.ToString());
        using var heavy = Fixture.Open(builder.Build());
        using var other = Fixture.Open("form.pdf");
        var page = Sheet.Blank(2480, 3508);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        // Reading the page is not interruptible: only its drawing is measured.
        heavy.DrawPage(0, Sheet.Blank(1, 1), Matrix3x2.CreateScale(0.001f), new(0, 0, 1, 1), Token);
        var drawing = Task.Run(() => heavy.DrawPage(0, page, Matrix3x2.CreateScale(300 / 72f), page.Whole(), stop.Token), Token);
        await Task.Delay(300, Token);
        Assert.False(drawing.IsCompleted, "The page is not heavy enough for this test.");

        var watch = Stopwatch.StartNew();
        other.Draw(0, 72);
        Assert.InRange(watch.ElapsedMilliseconds, 0, 2000);
        Assert.False(drawing.IsCompleted, "The other document waited for the end of the drawing.");

        watch.Restart();
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => drawing);
        Assert.InRange(watch.ElapsedMilliseconds, 0, 2000);
        heavy.Draw(0, 10);
    }

    [Theory]
    [InlineData("rotated.pdf", 4)]
    [InlineData("gray.png", 1)]
    public void Only_existing_pages_can_be_asked_for(string file, int count)
    {
        using var document = Fixture.Open(file);
        Assert.Throws<ArgumentOutOfRangeException>(() => document.GetPageSize(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.GetPageSize(count));
    }
}
