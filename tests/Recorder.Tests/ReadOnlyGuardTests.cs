using System.Net;
using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;
using PrinterApp.Recorder.Reading;

namespace PrinterApp.Recorder.Tests;

/// <summary>Nothing but a reading can leave the recorder.</summary>
public sealed class ReadOnlyGuardTests
{
    private static readonly PrinterAddress Printer = new(IPAddress.Loopback);
    private static readonly Uri Ipp = Printer.Uri(631, PrinterAddress.IppPath);
    private static readonly Uri Page = Printer.Uri(80, "/DevMgmt/ProductStatusDyn.xml");

    /// <summary>In the place of the network: notes what would have left.</summary>
    private sealed class Network : HttpMessageHandler
    {
        public List<(string Method, Uri Address, byte[] Body)> Sent { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Sent.Add((request.Method.Method, request.RequestUri!, request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken)));
            return new(HttpStatusCode.OK);
        }
    }

    private static HttpRequestMessage Post(Uri address, byte[] body, string type = "application/ipp") =>
        new(HttpMethod.Post, address) { Content = new ByteArrayContent(body) { Headers = { ContentType = new(type) } } };

    private static byte[] Message(int operation, byte[]? document = null) => IppWriter.Write(
        new(new(2, 0), (ushort)operation, 1, [new(IppTag.OperationAttributes, new IppAttributes().Add("attributes-charset", IppValue.Text(IppTag.Charset, "utf-8")))])
        { Document = document ?? [] });

    private static async Task AssertRefusedAsync(HttpRequestMessage request)
    {
        using var network = new Network();
        using var http = ReadOnlyGuard.CreateClient(Printer, network);
        using (request) await Assert.ThrowsAsync<RefusedRequestException>(() => http.SendAsync(request, TestContext.Current.CancellationToken));
        Assert.Empty(network.Sent);
    }

    [Fact]
    public async Task Pages_and_Get_Printer_Attributes_go_through()
    {
        using var network = new Network();
        using var http = ReadOnlyGuard.CreateClient(Printer, network);
        var message = Message((int)IppOperation.GetPrinterAttributes);
        foreach (var path in RecordedPaths.Web) await http.GetAsync(Printer.Uri(80, path), TestContext.Current.CancellationToken);
        foreach (var path in RecordedPaths.Scanner) await http.GetAsync(Printer.Uri(8080, path), TestContext.Current.CancellationToken);
        await http.SendAsync(Post(Ipp, message), TestContext.Current.CancellationToken);
        Assert.Equal(RecordedPaths.Web.Count + RecordedPaths.Scanner.Count + 1, network.Sent.Count);
        Assert.Equal(("POST", Ipp), (network.Sent[^1].Method, network.Sent[^1].Address));
        Assert.Equal(message, network.Sent[^1].Body);
    }

    [Fact]
    public async Task No_other_IPP_operation_goes_through()
    {
        using var network = new Network();
        using var http = ReadOnlyGuard.CreateClient(Printer, network);
        for (var operation = 0; operation <= ushort.MaxValue; operation += operation < 0x100 || operation >= 0x4000 && operation < 0x4100 ? 1 : 251)
        {
            if (operation == (int)IppOperation.GetPrinterAttributes) continue;
            using var request = Post(Ipp, Message(operation));
            await Assert.ThrowsAsync<RefusedRequestException>(() => http.SendAsync(request, TestContext.Current.CancellationToken));
        }
        Assert.Empty(network.Sent);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [InlineData("PATCH")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    [InlineData("TRACE")]
    [InlineData("CONNECT")]
    [InlineData("INVENTED")]
    public Task No_other_method_goes_through(string method) => AssertRefusedAsync(new(new(method), Page));

    [Theory]
    [InlineData("http://127.0.0.1/DevMgmt/ProductStatusDyn.xml?reset=1")]
    [InlineData("http://127.0.0.1/reset")]
    [InlineData("http://127.0.0.1:8080/eSCL/ScanJobs/1/NextDocument")]
    [InlineData("http://127.0.0.1:9100/DevMgmt/ProductStatusDyn.xml")]
    [InlineData("http://127.0.0.2/DevMgmt/ProductStatusDyn.xml")]
    [InlineData("https://127.0.0.1/DevMgmt/ProductStatusDyn.xml")]
    [InlineData("http://user@127.0.0.1/DevMgmt/ProductStatusDyn.xml")]
    public Task No_other_address_goes_through(string address) => AssertRefusedAsync(new(HttpMethod.Get, address));

    [Fact]
    public async Task Nothing_hides_in_an_allowed_request()
    {
        var allowed = Message((int)IppOperation.GetPrinterAttributes);
        await AssertRefusedAsync(new(HttpMethod.Get, Page) { Content = new StringContent("x") });
        await AssertRefusedAsync(new(HttpMethod.Get, Page) { Headers = { { "X-HTTP-Method-Override", "PUT" } } });
        await AssertRefusedAsync(Post(Page, allowed));
        await AssertRefusedAsync(Post(Ipp, allowed, "text/xml"));
        await AssertRefusedAsync(Post(Ipp, allowed[..^1]));
        await AssertRefusedAsync(Post(Ipp, Message((int)IppOperation.GetPrinterAttributes, [1, 2, 3])));
        await AssertRefusedAsync(new(HttpMethod.Post, Ipp));
    }

    /// <summary>In the compiled program: neither a comment nor the state of the source tree matters.</summary>
    [Fact]
    public void The_guard_is_the_only_way_to_the_network() =>
        Assert.Equal([nameof(ReadOnlyGuard)], NetworkUse.Users(typeof(ReadOnlyGuard).Assembly.Location));

    [Fact]
    public void Another_way_would_be_seen() =>
        Assert.Contains(nameof(PrinterSim.Http.LoopbackServer), NetworkUse.Users(typeof(PrinterSim.Http.LoopbackServer).Assembly.Location));
}
