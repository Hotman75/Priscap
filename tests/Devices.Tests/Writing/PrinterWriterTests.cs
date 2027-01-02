using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using PrinterApp.Devices.Settings;
using PrinterApp.Devices.Writing;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.Tests;

namespace PrinterApp.Devices.Tests.Writing;

/// <summary>Against a small server that does only what each test says.</summary>
public sealed class PrinterWriterTests : IDisposable
{
    private readonly HttpListener _server = new();
    private readonly List<string> _requests = [], _notes = [];
    private readonly List<WriteOutcome> _sent = [];
    private readonly int _port;
    private volatile bool _isOver;
    private string _page = Page("ink-very-low");
    private string? _redirection;
    private Action? _onceRead;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public PrinterWriterTests()
    {
        using (var free = new TcpListener(IPAddress.Loopback, 0))
        {
            free.Start();
            _port = ((IPEndPoint)free.LocalEndpoint).Port;
        }
        _server.Prefixes.Add($"http://127.0.0.1:{_port}/");
        _server.Start();
    }

    public void Dispose() => _server.Close();

    [Fact]
    public async Task What_was_taken_is_checked_on_the_page() =>
        await SendAsync(WriteOutcome.Done, puts: 1, () => _page = Page("ink-acknowledged"));

    [Fact]
    public async Task What_was_not_taken_is_said_and_never_sent_again() =>
        await SendAsync(WriteOutcome.NotTaken, puts: 1, () => { });

    [Fact]
    public async Task Another_value_that_moved_is_noticed() => await SendAsync(WriteOutcome.DoneWithOtherChanges, puts: 1,
        () => _page = Page("ink-acknowledged").Replace("MeasuredQuantityState>veryLow<", "MeasuredQuantityState>low<", StringComparison.Ordinal));

    [Theory]
    [InlineData("fr", nameof(WriteOutcome.Done))]
    [InlineData("de", nameof(WriteOutcome.DoneWithOtherChanges))]
    public async Task A_page_read_while_the_printer_still_changes_is_read_again(string then, string expected)
    {
        _page = Language("en", "en");
        await SendAsync(Enum.Parse<WriteOutcome>(expected), puts: 1, () =>
        {
            _page = Language("fr", "de");
            _onceRead = () => _page = Language("fr", then);
        }, write: PrinterWrite.ScreenLanguageTo(LanguageCode.Read("fr")!.Value));
        Assert.Contains(_notes, n => n.EndsWith("different now: DeviceLanguage, PreferredLanguage", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_lost_answer_does_not_hide_that_it_was_taken() =>
        await SendAsync(WriteOutcome.Done, puts: 1, () => _page = Page("ink-acknowledged"), isAnswerLost: true);

    [Fact]
    public async Task Nothing_is_sent_when_the_printer_does_not_offer_it()
    {
        _page = Page("ink-acknowledged");
        await SendAsync(WriteOutcome.NotOffered, puts: 0, () => { });
    }

    [Fact]
    public async Task What_the_app_never_changes_is_refused_even_if_the_printer_offers_it()
    {
        await SendAsync(WriteOutcome.NotOffered, puts: 0, () => { }, write: Forged("<dd:Password>new</dd:Password>"));
        Assert.Empty(_requests);
    }

    [Fact]
    public async Task A_page_that_cannot_be_read_proves_nothing() => await SendAsync(WriteOutcome.Unverified, puts: 1, () => _page = "<cut");

    [Fact]
    public async Task Nothing_is_sent_when_the_page_cannot_be_read()
    {
        _page = "<cut";
        await SendAsync(WriteOutcome.NotOffered, puts: 0, () => { });
    }

    [Fact]
    public async Task A_redirection_is_not_followed()
    {
        _redirection = $"http://127.0.0.1:{_port}/elsewhere";
        await SendAsync(WriteOutcome.NotTaken, puts: 1, () => { });
        Assert.Contains(_notes, n => n.EndsWith("answered 307", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Who_no_longer_waits_does_not_prevent_the_check()
    {
        using var leaving = new CancellationTokenSource();
        await SendAsync(WriteOutcome.Done, puts: 1, () => (_page, _) = (Page("ink-acknowledged"), leaving.CancelAsync()), token: leaving.Token);
    }

    private async Task SendAsync(WriteOutcome expected, int puts, Action onPut, bool isAnswerLost = false, CancellationToken? token = null, PrinterWrite? write = null)
    {
        var serving = ServeAsync(onPut, isAnswerLost);
        var writer = new PrinterWriter("127.0.0.1", [new(ServiceType.Escl, _port, null, DiscoveredService.NoText)], new ProbeOptions(), _notes.Add, (_, result) => _sent.Add(result));
        var outcome = await writer.SendAsync(write ?? PrinterWrite.ContinueWithCartridge("CMY"), token ?? Cancel);
        _isOver = true;
        Assert.Equal(puts == 0 ? [] : [WriteOutcome.Unverified, expected], _sent);
        _server.Stop();
        await serving;

        Assert.Equal(expected, outcome);
        Assert.Equal(puts, _requests.Count(r => r == "PUT"));
        Assert.EndsWith($": {expected}", _notes[^1], StringComparison.Ordinal);
    }

    /// <summary>The code has no way to make such a form: this goes round it on purpose.</summary>
    private static PrinterWrite Forged(string body)
    {
        Func<ReadOnlyMemory<byte>, bool> always = _ => true;
        Func<ReadOnlyMemory<byte>, ReadOnlyMemory<byte>, bool> same = (_, _) => true;
        return (PrinterWrite)Activator.CreateInstance(typeof(PrinterWrite), BindingFlags.Instance | BindingFlags.NonPublic, null,
            [PrinterWriteKind.Sleep, "forged", "/DevMgmt/ProductConfigDyn.xml", body, always, always, same], null)!;
    }

    private async Task ServeAsync(Action onPut, bool isAnswerLost)
    {
        while (true)
        {
            HttpListenerContext context;
            try
            {
                context = await _server.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException && _isOver)
            {
                return;
            }
            _requests.Add(context.Request.HttpMethod);
            if (context.Request.HttpMethod == "PUT")
            {
                onPut();
                if (isAnswerLost)
                {
                    context.Response.Abort();
                    continue;
                }
                if (_redirection is not null) (context.Response.StatusCode, context.Response.RedirectLocation) = (307, _redirection);
            }
            else
            {
                context.Response.ContentType = "text/xml";
                await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(_page), Cancel);
                _onceRead?.Invoke();
            }
            context.Response.Close();
        }
    }

    private static string Language(string screen, string preferred) =>
        File.ReadAllText(Path.Combine(SourceTree.Root, "tests/Fixtures/hp-officejet-5740/ledm/ProductConfigDyn.xml"))
            .Replace(">en</dd:DeviceLanguage>", $">{screen}</dd:DeviceLanguage>", StringComparison.Ordinal)
            .Replace(">en</dd:PreferredLanguage>", $">{preferred}</dd:PreferredLanguage>", StringComparison.Ordinal);

    private static string Page(string name) =>
        File.ReadAllText(Path.Combine(SourceTree.Root, "tests/Fixtures/hp-officejet-5740/ledm", $"ConsumableConfigDyn.{name}.xml"));
}
