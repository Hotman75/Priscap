using System.Net;
using System.Net.Sockets;
using System.Text;
using PrinterApp.Ipp.Client;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Ipp.Tests;

public class IppClientFailureTests
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_answer_to_another_request_is_refused()
    {
        var error = await FailureAsync(r => FakePrinter.Ok(IppWriter.Write(new(new(2, 0), 0, r.Message.RequestId + 1, []))));
        Assert.Equal(IppTransportError.WrongRequestId, error.Error);
    }

    [Fact]
    public async Task A_web_page_is_not_an_answer()
    {
        var error = await FailureAsync(_ => FakePrinter.Ok("<html>Hello</html>"u8.ToArray()));
        Assert.Equal(IppTransportError.InvalidResponse, error.Error);
    }

    [Fact]
    public async Task An_http_refusal_gives_its_code()
    {
        var error = await FailureAsync(_ => FakePrinter.Http("401 Unauthorized", []));
        Assert.Equal((IppTransportError.HttpStatus, HttpStatusCode.Unauthorized), (error.Error, error.HttpStatus));
    }

    [Fact]
    public async Task A_redirection_is_never_followed()
    {
        using var other = new FakePrinter(FakePrinter.Ipp(IppStatus.Ok));
        var error = await FailureAsync(_ => FakePrinter.Http("307 Temporary Redirect", [], $"Location: http://127.0.0.1:{other.Port}/\r\n"));
        Assert.Equal(IppTransportError.Redirected, error.Error);
        Assert.Empty(other.Requests);
    }

    [Theory]
    [InlineData("HTTP/1.1 200 OK\r\nContent-Length: 5000\r\n\r\n")]
    [InlineData("HTTP/1.1 200 OK\r\nConnection: close\r\n\r\n")]
    public async Task A_huge_answer_is_not_read_to_the_end(string head)
    {
        var error = await FailureAsync(_ => [.. Encoding.ASCII.GetBytes(head), .. new byte[5000]], new() { MaximumResponseLength = 4096 });
        Assert.Equal(IppTransportError.ResponseTooLarge, error.Error);
    }

    [Fact]
    public async Task An_answer_cut_short_is_a_lost_connection()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var serving = Task.Run(async () =>
        {
            using var connection = await listener.AcceptTcpClientAsync(Stop);
            await HttpRequestReader.ReadAsync(connection.GetStream());
            await connection.GetStream().WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 100\r\n\r\nabc"u8.ToArray(), Stop);
        }, Stop);
        using var client = new IppClient(new($"ipp://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/"));
        var error = await Assert.ThrowsAsync<IppTransportException>(() => client.GetPrinterAttributesAsync(cancellationToken: Stop));
        Assert.Equal(IppTransportError.ConnectionLost, error.Error);
        await serving;
    }

    [Fact]
    public async Task A_closed_port_is_a_refusal()
    {
        // Held without listening: no other test can be given this port meanwhile.
        using var held = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        held.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)held.LocalEndPoint!).Port;
        using var client = new IppClient(new($"ipp://127.0.0.1:{port}/ipp/print"));
        var error = await Assert.ThrowsAsync<IppTransportException>(() => client.GetPrinterAttributesAsync(cancellationToken: Stop));
        Assert.Equal(IppTransportError.ConnectionRefused, error.Error);
    }

    [Fact]
    public async Task A_silent_printer_ends_in_a_timeout_and_a_cancellation_stays_one()
    {
        using var silence = new ManualResetEventSlim();
        using var printer = new FakePrinter(_ => { silence.Wait(Stop); return []; });
        using var client = printer.Client(new() { AnswerTimeout = TimeSpan.FromMilliseconds(200) });
        var error = await Assert.ThrowsAsync<IppTransportException>(() => client.GetPrinterAttributesAsync(cancellationToken: Stop));
        Assert.Equal(IppTransportError.Timeout, error.Error);

        // Far from its own limit: on a busy machine, the two could come together.
        using var patient = printer.Client(new() { AnswerTimeout = TimeSpan.FromMinutes(1) });
        using var cancelled = new CancellationTokenSource(50);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => patient.GetPrinterAttributesAsync(cancellationToken: cancelled.Token));
        silence.Set();
    }

    [Fact]
    public async Task A_slow_document_is_not_a_timeout_as_long_as_it_moves()
    {
        using var printer = new FakePrinter(FakePrinter.Ipp(IppStatus.Ok));
        using var client = printer.Client(new() { DocumentStallTimeout = TimeSpan.FromSeconds(2) });
        var response = await client.SendDocumentAsync(1, new(new SlowStream(pieces: 10, TimeSpan.FromMilliseconds(300)), "image/urf"), cancellationToken: Stop);
        Assert.True(response.IsSuccess);
    }

    [Fact]
    public async Task A_document_that_cannot_be_read_keeps_its_own_error()
    {
        using var printer = new FakePrinter(FakePrinter.Ipp(IppStatus.Ok));
        using var client = printer.Client();
        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            client.SendDocumentAsync(1, new(new SlowStream(pieces: 2, TimeSpan.Zero, new InvalidDataException("damaged")), "image/urf"), cancellationToken: Stop));
        Assert.Equal("damaged", error.Message);
    }

    [Theory]
    [InlineData("ipp://printer.local/ipp/print", "http://printer.local:631/ipp/print")]
    [InlineData("ipps://printer.local/ipp/print", "https://printer.local:631/ipp/print")]
    [InlineData("ipps://user:secret@printer.local:8443/a?b=c", "https://printer.local:8443/a?b=c")]
    [InlineData("ipp://[::1]:8631/ipp/print", "http://[::1]:8631/ipp/print")]
    [InlineData("ipp://printer.local:80/ipp/print", "http://printer.local/ipp/print")]
    public void Addresses_become_http_addresses(string printer, string expected) =>
        Assert.Equal(expected, IppUri.ToHttp(new(printer)).AbsoluteUri);

    [Fact]
    public void Other_addresses_are_refused() => Assert.Throws<ArgumentException>(() => new IppClient(new("http://printer.local/")));

    private static async Task<IppTransportException> FailureAsync(Func<ReceivedRequest, byte[]> answer, IppClientOptions? options = null)
    {
        using var printer = new FakePrinter(answer);
        using var client = printer.Client(options);
        return await Assert.ThrowsAsync<IppTransportException>(() => client.GetPrinterAttributesAsync(cancellationToken: Stop));
    }

    /// <summary>Gives a few bytes at a time, then ends, or fails.</summary>
    private sealed class SlowStream(int pieces, TimeSpan pause, Exception? failure = null) : MemoryStream
    {
        private int _left = pieces;

        public override bool CanSeek => false;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(pause, cancellationToken);
            if (_left-- > 0) return 10;
            return failure is null ? 0 : throw failure;
        }
    }
}
