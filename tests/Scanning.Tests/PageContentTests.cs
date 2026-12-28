using System.IO.Pipelines;
using PrinterApp.Scanning.Escl;

namespace PrinterApp.Scanning.Tests;

public class PageContentTests
{
    private static readonly byte[] Whole = [.. ScriptedScanner.Picture, 0xFF, 0xD9, 0, 0];

    [Fact]
    public async Task Takes_a_whole_page_without_a_length() =>
        Assert.Equal(Whole, (await ReceiveAsync(Whole)).Data.ToArray());

    [Fact]
    public async Task Sees_that_a_page_without_a_length_was_cut() =>
        Assert.Equal(ScanError.ContactLost, (await Assert.ThrowsAsync<ScanException>(() => ReceiveAsync(ScriptedScanner.Picture))).Error);

    private static async Task<ScannedPage> ReceiveAsync(byte[] data)
    {
        // Unlike a memory stream, a pipe does not know its length.
        using var response = new HttpResponseMessage { Content = new StreamContent(PipeReader.Create(new(data)).AsStream()) };
        Assert.Null(response.Content.Headers.ContentLength);
        return await PageContent.ReceiveAsync(response, 1, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }
}
