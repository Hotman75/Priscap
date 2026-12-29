using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PrinterApp.Updates.Tests.Tools;

/// <summary>Publishes a release on this computer, the way GitHub describes it.</summary>
internal sealed class ReleaseServer : IDisposable
{
    public const string Product = "Sample";

    private readonly HttpListener _listener = new();
    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly string _address;
    private readonly List<string> _requests = [];

    public ReleaseServer(string version = "0.2.0")
    {
        Version = version;
        Package = PackageOf(("Sample.exe", "new program"), ("LICENSE.txt", "new license"));
        Signature = Sign(Name, Package);
        using (var probe = new TcpListener(IPAddress.Loopback, 0))
        {
            probe.Start();
            _address = $"http://127.0.0.1:{((IPEndPoint)probe.LocalEndpoint).Port}/";
        }
        _listener.Prefixes.Add(_address);
        _listener.Start();
        _ = AnswerAsync();
    }

    public string Version { get; set; }

    public string Name => $"{Product}-{Version}-win-x64-portable.zip";

    public byte[] Package { get; set; }

    public string Signature { get; set; }

    public string Notes { get; set; } = "## English\n- Faster.\n\n## Français\n- Plus rapide.\n";

    public int Status { get; set; } = 200;

    /// <summary>The package is not sent before this ends.</summary>
    public Task Hold { get; set; } = Task.CompletedTask;

    public string PublicKey => Convert.ToBase64String(_key.ExportSubjectPublicKeyInfo());

    public Uri Latest => new(_address + "latest");

    public UpdateFeed Feed => new(Latest, PublicKey, Product);

    /// <summary>The headers and the path of each request.</summary>
    public IReadOnlyList<string> Requests
    {
        get { lock (_requests) return [.. _requests]; }
    }

    public string Sign(string name, byte[] package) =>
        Convert.ToBase64String(_key.SignData(PackageSignature.SignedText(name, SHA256.HashData(package)), HashAlgorithmName.SHA256));

    public string Describe() => JsonSerializer.Serialize(new
    {
        tag_name = $"v{Version}",
        body = Notes,
        assets = new[]
        {
            new { name = Name, size = Package.Length, browser_download_url = _address + "package" },
            new { name = $"{Name}.sig", size = Signature.Length, browser_download_url = _address + "signature" },
        },
    });

    public static byte[] PackageOf(params (string Name, string Text)[] files)
    {
        using var bytes = new MemoryStream();
        using (var archive = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, text) in files)
            {
                using var stream = archive.CreateEntry($"sample-folder/{name}").Open();
                stream.Write(Encoding.UTF8.GetBytes(text));
            }
        }
        return bytes.ToArray();
    }

    private async Task AnswerAsync()
    {
        try
        {
            while (true) await AnswerAsync(await _listener.GetContextAsync());
        }
        catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
        {
            // Closed.
        }
    }

    private async Task AnswerAsync(HttpListenerContext context)
    {
        var path = context.Request.Url!.AbsolutePath;
        lock (_requests) _requests.Add($"{path} {context.Request.Headers}");
        if (path == "/package") await Hold;
        var content = path switch
        {
            "/latest" => Encoding.UTF8.GetBytes(Describe()),
            "/package" => Package,
            _ => Encoding.UTF8.GetBytes(Signature),
        };
        try
        {
            context.Response.StatusCode = Status;
            context.Response.ContentLength64 = content.Length;
            await context.Response.OutputStream.WriteAsync(content);
            context.Response.Close();
        }
        catch (HttpListenerException)
        {
            // The client gave up.
        }
    }

    public void Dispose()
    {
        _listener.Close();
        _key.Dispose();
    }
}
