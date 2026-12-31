using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using PrinterApp.App.Documents;
using PrinterApp.App.Phone;
using PrinterApp.Bridge.Contract;
using PrinterApp.Phone;

namespace PrinterApp.App.Tests.Tools;

/// <summary>A phone and the service that lets it in, on addresses that only this computer can reach.</summary>
public abstract class PhoneTest : ScanTest
{
    private readonly ConcurrentQueue<PhoneState> _states = [];
    private readonly ConcurrentQueue<Exception> _failures = [];
    private readonly HttpClient _client = new();

    protected PhoneTest() => Phone = Start(new());

    internal PhoneService Phone { get; private set; }

    internal FakeNetworks Networks { get; } = new();

    internal FakeConverter Converter { get; } = new();

    /// <summary>What the screen was told, in order.</summary>
    internal IReadOnlyList<PhoneState> States => [.. _states];

    /// <summary>What the service wrote in the journal.</summary>
    protected IReadOnlyList<Exception> Failures => [.. _failures];

    protected string PhoneFolder => Path.Combine(System.Documents, "phone");

    protected override void Dispose(bool isDisposing)
    {
        Phone.Dispose();
        _client.Dispose();
        base.Dispose(isDisposing);
    }

    private PhoneService Start(PhoneLimits limits, TimeSpan? patience = null)
    {
        var setup = new PhoneSetup("test", Networks, Converter, path => path == "index.html" ? new(new MemoryStream("page"u8.ToArray()), "text/html") : null, () => throw new InvalidOperationException("No settings here."))
        {
            Pace = TimeSpan.FromMilliseconds(20),
            Patience = patience ?? TimeSpan.FromMinutes(5),
            Limits = limits,
        };
        var service = new PhoneService(setup, PhoneFolder, Work, Content, _failures.Enqueue);
        service.Changed += _states.Enqueue;
        return service;
    }

    protected void Restart(PhoneLimits? limits = null, TimeSpan? patience = null)
    {
        Phone.Dispose();
        _states.Clear();
        Phone = Start(limits ?? new(), patience);
    }

    protected async Task OpenAsync()
    {
        Phone.Open("a");
        await UntilAsync(() => Phone.State.Stage == PhoneStage.Ready);
    }

    /// <summary>Asked as a phone would, with the address read in the code.</summary>
    protected Task<HttpResponseMessage> AskAsync(string path, string? address = null) => AskAsync(HttpMethod.Get, path, null, null, address);

    protected async Task<HttpStatusCode> SendAsync(string name, byte[] content)
    {
        using var answer = await AskAsync(HttpMethod.Put, "files", name, content, null);
        return answer.StatusCode;
    }

    private async Task<HttpResponseMessage> AskAsync(HttpMethod method, string path, string? name, byte[]? content, string? address)
    {
        var asked = new Uri((address ?? Phone.Address ?? throw new InvalidOperationException("No code shows.")) + path);
        using var request = new HttpRequestMessage(method, asked);
        // Windows lets anybody listen there, under that name only.
        request.Headers.Host = $"localhost:{asked.Port}";
        if (content is not null)
        {
            request.Content = new ByteArrayContent(content);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            request.Headers.Add("X-File-Name", Uri.EscapeDataString(name!));
        }
        return await _client.SendAsync(request, Cancel);
    }

    internal static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    internal sealed class FakeNetworks : ILocalNetworks
    {
        public LocalNetwork? Now { get; set; } = Home();

        /// <summary>How many of the next readings find nothing.</summary>
        public int Missing { get; set; }

        /// <summary>How many of the next readings fail.</summary>
        public int Failing { get; set; }

        public LocalNetwork? Find(string folder)
        {
            if (Failing > 0)
            {
                Failing--;
                throw new InvalidOperationException("No answer.");
            }
            if (Missing == 0) return Now;
            Missing--;
            return null;
        }

        public static LocalNetwork Home() => new("Home", false, IPAddress.Loopback, 8, [new("localhost", FreePort(), "/test/")]);
    }

    internal sealed class FakeConverter : IPictureConverter
    {
        /// <summary>What the photo becomes. Null when it cannot be read.</summary>
        public byte[]? Result { get; set; }

        /// <summary>What the pages of a TIFF become. Null when it cannot be read.</summary>
        public IReadOnlyList<byte[]>? Pages { get; set; }

        public bool TryConvert(string photo, string jpeg)
        {
            if (Result is null) return false;
            File.WriteAllBytes(jpeg, Result);
            return true;
        }

        public bool TrySplit(string tiff, Func<Stream> newPage, CancellationToken cancellationToken)
        {
            foreach (var page in Pages ?? []) newPage().Write(page);
            return Pages is not null;
        }
    }
}
