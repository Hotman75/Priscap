using System.Diagnostics;
using System.Net;
using System.Text.Json;

namespace PrinterApp.Phone.Tests;

public sealed class PhoneServerTests
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_page_and_its_parts_are_given_to_whoever_has_the_address()
    {
        using var phone = new OpenPhone();
        using var page = await phone.GetAsync("");
        using var part = await phone.GetAsync("page.js");

        Assert.Equal("index.html", await page.Content.ReadAsStringAsync(Stop));
        Assert.Equal("page.js", await part.Content.ReadAsStringAsync(Stop));
        Assert.Contains("default-src 'none'", page.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.True(page.Headers.CacheControl!.NoStore);
        Assert.Equal("no-referrer", page.Headers.GetValues("Referrer-Policy").Single());
    }

    [Fact]
    public async Task Without_the_exact_secret_everything_is_refused()
    {
        using var phone = new OpenPhone();
        var path = phone.Server.Path;
        string[] others = ["/", "/test/", $"/test/{new string('0', 32)}/", $"/test/{new string('0', 32)}/state", path.ToUpperInvariant(), path + "../", path[..^1] + "0/"];
        foreach (var other in others)
        {
            using var answer = await phone.Client.GetAsync(new Uri($"http://localhost:{phone.Port}{other}"), Stop);
            Assert.False(answer.IsSuccessStatusCode, other);
        }
        using var stranger = new HttpRequestMessage(HttpMethod.Put, new Uri($"http://localhost:{phone.Port}/test/files")) { Content = new ByteArrayContent([1]) };
        stranger.Headers.Add("X-File-Name", "a.pdf");
        using var refused = await phone.Client.SendAsync(stranger, Stop);
        Assert.False(refused.IsSuccessStatusCode);
        Assert.Empty(phone.Desk.Received);
    }

    [Fact]
    public void The_secret_changes_each_time()
    {
        using var first = new OpenPhone();
        using var second = new OpenPhone();
        Assert.NotEqual(first.Server.Path, second.Server.Path);
        Assert.Equal("/test/".Length + 33, first.Server.Path.Length);
    }

    [Theory]
    [InlineData("GET", "files")]
    [InlineData("GET", "scan-0.jpg")]
    [InlineData("GET", "scan-3.jpg")]
    [InlineData("GET", "scan--1.jpg")]
    [InlineData("GET", "scan-.jpg")]
    [InlineData("GET", "print")]
    [InlineData("POST", "files")]
    [InlineData("DELETE", "scan.pdf")]
    [InlineData("OPTIONS", "files")]
    public async Task Nothing_else_exists(string method, string path)
    {
        using var phone = new OpenPhone();
        using var request = new HttpRequestMessage(new(method), phone.At(path));
        using var answer = await phone.Client.SendAsync(request, Stop);
        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
    }

    [Fact]
    public async Task The_page_learns_what_it_can_offer()
    {
        using var phone = new OpenPhone(new(LargestFile: 1234));
        using var answer = await phone.GetAsync("state");
        using var state = JsonDocument.Parse(await answer.Content.ReadAsStringAsync(Stop));
        Assert.Equal("Some app", state.RootElement.GetProperty("product").GetString());
        Assert.Equal("Desk <1>", state.RootElement.GetProperty("computer").GetString());
        Assert.Equal(2, state.RootElement.GetProperty("scanPages").GetInt32());
        Assert.Equal(1234, state.RootElement.GetProperty("largestFile").GetInt64());
    }

    [Fact]
    public async Task A_file_arrives_whole_with_its_name()
    {
        using var phone = new OpenPhone();
        var content = new byte[3_000_000];
        new Random(1).NextBytes(content);
        using var answer = await phone.SendAsync("Été à la mer.jpg", new ByteArrayContent(content));
        Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);
        var (name, received) = Assert.Single(phone.Desk.Received);
        Assert.Equal("Été à la mer.jpg", name);
        Assert.Equal(content, received);
    }

    [Theory]
    [InlineData(PhoneReceipt.Unsupported, HttpStatusCode.UnsupportedMediaType)]
    [InlineData(PhoneReceipt.Damaged, HttpStatusCode.UnprocessableEntity)]
    [InlineData(PhoneReceipt.Full, HttpStatusCode.InsufficientStorage)]
    public async Task The_phone_learns_why_a_file_is_not_kept(PhoneReceipt receipt, HttpStatusCode expected)
    {
        using var phone = new OpenPhone();
        phone.Desk.Receipt = receipt;
        using var answer = await phone.SendAsync("a.xyz", new ByteArrayContent([1]));
        Assert.Equal(expected, answer.StatusCode);
    }

    [Fact]
    public async Task A_file_without_name_or_length_or_too_large_is_refused()
    {
        using var phone = new OpenPhone(new(LargestFile: 10));
        using var unnamed = await phone.SendAsync(null, new ByteArrayContent([1]));
        using var large = await phone.SendAsync("a.pdf", new ByteArrayContent(new byte[11]));
        using var endless = await phone.SendAsync("a.pdf", new Endless());
        using var exact = await phone.SendAsync("a.pdf", new ByteArrayContent(new byte[10]));
        Assert.Equal(HttpStatusCode.BadRequest, unnamed.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, large.StatusCode);
        Assert.Equal(HttpStatusCode.LengthRequired, endless.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, exact.StatusCode);
        Assert.Single(phone.Desk.Received);
    }

    [Fact]
    public async Task Scans_are_saved_under_their_name()
    {
        using var phone = new OpenPhone();
        using var all = await phone.GetAsync("scan.pdf");
        using var second = await phone.GetAsync("scan-2.jpg");
        Assert.Equal("all", await all.Content.ReadAsStringAsync(Stop));
        Assert.Equal("application/pdf", all.Content.Headers.ContentType!.MediaType);
        Assert.Equal("Été 1.pdf", all.Content.Headers.ContentDisposition!.FileNameStar);
        Assert.Equal("page 2", await second.Content.ReadAsStringAsync(Stop));

        phone.Desk.ScanPages = 0;
        using var gone = await phone.GetAsync("scan.pdf");
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task Another_network_is_refused_and_does_not_keep_the_code_alive()
    {
        using var phone = new OpenPhone(isNear: (_, _) => false);
        await Task.Delay(300, Stop);
        using var answer = await phone.GetAsync("");
        Assert.Equal(HttpStatusCode.Forbidden, answer.StatusCode);
        Assert.True(phone.Server.Silence > TimeSpan.FromMilliseconds(250));
    }

    [Fact]
    public async Task A_request_ends_the_silence()
    {
        using var phone = new OpenPhone();
        await Task.Delay(1500, Stop);
        using var answer = await phone.GetAsync("");
        Assert.True(phone.Server.Silence < TimeSpan.FromMilliseconds(1200));
    }

    [Fact]
    public async Task A_large_file_refused_before_its_end_is_answered_all_the_same()
    {
        using var phone = new OpenPhone();
        phone.Desk.Receipt = PhoneReceipt.Full;
        phone.Desk.OnReceive = (_, _) => Task.CompletedTask;
        using var answer = await phone.SendAsync("a.pdf", new ByteArrayContent(new byte[20_000_000]));
        Assert.Equal(HttpStatusCode.InsufficientStorage, answer.StatusCode);
    }

    [Fact]
    public async Task A_page_left_open_does_not_keep_the_code_alive()
    {
        using var phone = new OpenPhone();
        await Task.Delay(300, Stop);
        using var answer = await phone.GetAsync("state");
        Assert.True(answer.IsSuccessStatusCode);
        Assert.True(phone.Server.Silence > TimeSpan.FromMilliseconds(250));
    }

    [Fact]
    public async Task A_long_transfer_is_not_a_silence()
    {
        using var phone = new OpenPhone();
        var silence = TimeSpan.MaxValue;
        phone.Desk.OnReceive = async (_, _) =>
        {
            await Task.Delay(300, Stop);
            silence = phone.Server.Silence;
        };
        using var sent = await phone.SendAsync("a.pdf", new ByteArrayContent([1]));
        Assert.Equal(TimeSpan.Zero, silence);
    }

    [Fact]
    public async Task Too_many_requests_at_once_are_sent_back()
    {
        using var phone = new OpenPhone(new(MostAtOnce: 1));
        var started = new TaskCompletionSource();
        var end = new TaskCompletionSource();
        phone.Desk.OnReceive = async (_, _) =>
        {
            started.SetResult();
            await end.Task;
        };
        var sending = phone.SendAsync("a.pdf", new ByteArrayContent([1]));
        await started.Task.WaitAsync(Stop);
        using var busy = await phone.GetAsync("state");
        end.SetResult();
        using var sent = await sending;
        using var free = await phone.GetAsync("state");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, busy.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, sent.StatusCode);
        Assert.Equal(HttpStatusCode.OK, free.StatusCode);
    }

    [Fact]
    public async Task A_failure_is_reported_and_the_next_request_answered()
    {
        using var phone = new OpenPhone();
        phone.Desk.OnReceive = (_, _) => throw new InvalidDataException("Broken.");
        using var failed = await phone.SendAsync("a.pdf", new ByteArrayContent([1]));
        using var next = await phone.GetAsync("state");
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
        Assert.Equal("Broken.", Assert.Single(phone.Reported).Message);
    }

    [Fact]
    public async Task Closing_stops_a_transfer_under_way_and_frees_the_address()
    {
        using var phone = new OpenPhone();
        var started = new TaskCompletionSource();
        var ended = new TaskCompletionSource();
        phone.Desk.OnReceive = async (content, stop) =>
        {
            started.SetResult();
            try
            {
                await content.CopyToAsync(Stream.Null, stop);
            }
            finally
            {
                ended.SetResult();
            }
        };
        using var body = new StreamContent(new Stalled(1_000_000));
        body.Headers.ContentLength = 1_000_000;
        var sending = phone.SendAsync("a.pdf", body);
        await started.Task.WaitAsync(Stop);

        var watch = Stopwatch.StartNew();
        phone.Server.Dispose();
        phone.Server.Dispose();
        await ended.Task.WaitAsync(TimeSpan.FromSeconds(10), Stop);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
        await Assert.ThrowsAnyAsync<HttpRequestException>(() => phone.GetAsync("state"));

        using var again = PhoneServer.Open(new("localhost", phone.Port, "/test/"), phone.Desk, new(), (_, _) => true, phone.Reported.Enqueue);
        Assert.NotNull(again);
        Assert.Empty(phone.Reported);
        phone.Client.CancelPendingRequests();
        await Assert.ThrowsAnyAsync<Exception>(() => sending);
    }

    [Fact]
    public void An_address_that_Windows_does_not_give_is_no_failure()
    {
        // Nobody reserved it, unless the tests run as an administrator.
        using var server = PhoneServer.Open(new("+", OpenPhone.FreePort(), "/test/"), new FakeDesk(), new(), (_, _) => true, _ => { });
        Assert.SkipWhen(Environment.IsPrivilegedProcess, "An administrator may answer anywhere.");
        Assert.Null(server);
    }

    /// <summary>Does not say how long it is.</summary>
    private sealed class Endless : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => stream.WriteAsync(new byte[5]).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    /// <summary>Gives its beginning, enough for the client to send it at once, then nothing more.</summary>
    private sealed class Stalled(long length) : MemoryStream(new byte[length])
    {
        private bool _hasBegun;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_hasBegun) await Task.Delay(Timeout.Infinite, cancellationToken);
            _hasBegun = true;
            return await base.ReadAsync(buffer, cancellationToken);
        }
    }
}
