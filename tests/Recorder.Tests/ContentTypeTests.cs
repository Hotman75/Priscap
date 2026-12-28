using System.Net;
using PrinterApp.Recorder.Reading;

namespace PrinterApp.Recorder.Tests;

/// <summary>Some printers do not say what they answer.</summary>
public sealed class ContentTypeTests
{
    private sealed class Printer(byte[] body, string? type) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var content = new ByteArrayContent(body);
            if (type is not null) content.Headers.TryAddWithoutValidation("Content-Type", type);
            var isIpp = request.Method == HttpMethod.Post;
            return Task.FromResult(new HttpResponseMessage(isIpp ? HttpStatusCode.OK : HttpStatusCode.NotFound) { Content = isIpp ? content : new ByteArrayContent([]) });
        }
    }

    private static async Task<Answer> ReadAsync(byte[] body, string? type)
    {
        var address = new PrinterAddress(IPAddress.Loopback);
        using var http = ReadOnlyGuard.CreateClient(address, new Printer(body, type));
        return (await new PrinterReader(http, address).ReadAsync([], TestContext.Current.CancellationToken))[0];
    }

    [Theory]
    [InlineData(null)]
    [InlineData("application/ipp")]
    public async Task IPP_is_kept_when_the_type_is_right_or_absent(string? type)
    {
        var answer = await ReadAsync(InventedPrinter.Attributes, type);
        Assert.Null(answer.Problem);
        Assert.Equal(InventedPrinter.Attributes, answer.Body);
        Assert.Contains("printer-attributes.ipp", Recording.Create([answer]).Files.Keys);
    }

    [Theory]
    [InlineData("text/html")]
    [InlineData("application/octet-stream")]
    [InlineData("")]
    [InlineData("damaged")]
    public async Task Another_type_is_refused(string type)
    {
        var answer = await ReadAsync(InventedPrinter.Attributes, type);
        Assert.Null(answer.Body);
        Assert.Equal("Body not kept: not IPP", answer.Problem);
    }

    [Fact]
    public async Task Without_a_type_what_is_not_IPP_is_refused()
    {
        var answer = await ReadAsync("<html>Dupont</html>"u8.ToArray(), null);
        Assert.Null(answer.Body);
        Assert.Equal("Body not kept: damaged IPP", answer.Problem);
    }
}
