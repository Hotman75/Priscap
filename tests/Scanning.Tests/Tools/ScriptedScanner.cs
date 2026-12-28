using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace PrinterApp.Scanning.Tests;

/// <summary>A scanner that behaves as badly as a test wants: the simulator is always polite.</summary>
internal sealed class ScriptedScanner : IDisposable
{
    public const string Post = "POST ScanJobs", Status = "GET ScannerStatus", Next = "GET ScanJobs/7/NextDocument", Delete = "DELETE ScanJobs/7";

    /// <summary>The start of a JPEG picture, which is all that the client looks at.</summary>
    public static readonly byte[] Picture = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4];

    private readonly HttpListener _http = new();
    private readonly ConcurrentQueue<string> _requests = [];

    /// <param name="script">Gives the answer to a request such as "GET ScannerStatus", knowing how many times it has come.</param>
    public ScriptedScanner(Func<string, int, HttpListenerResponse, Task> script)
    {
        using (var free = new TcpListener(IPAddress.Loopback, 0))
        {
            free.Start();
            Address = new($"http://localhost:{((IPEndPoint)free.LocalEndpoint).Port}/eSCL");
        }
        _http.Prefixes.Add($"http://localhost:{Address.Port}/");
        _http.Start();
        _ = ServeAsync(script);
    }

    public Uri Address { get; }

    public int Count(string request) => _requests.Count(r => r == request);

    public void Dispose() => _http.Close();

    public static void Created(HttpListenerResponse response, string location = "/eSCL/ScanJobs/7")
    {
        response.StatusCode = 201;
        response.Headers["Location"] = location;
    }

    public static Task WriteAsync(HttpListenerResponse response, byte[] content) => response.OutputStream.WriteAsync(content).AsTask();

    /// <param name="others">How many scans of somebody else are listed too, in the same state.</param>
    public static Task WriteStatusAsync(HttpListenerResponse response, string feeder = "ScannerAdfLoaded", string? job = null, string state = "Idle", int? age = 0, int others = 0)
    {
        var jobs = string.Concat(Enumerable.Range(7, job is null ? 0 : 1 + others).Select(id =>
            $"<scan:JobInfo><pwg:JobUri>/eSCL/ScanJobs/{id}</pwg:JobUri><pwg:JobState>{job}</pwg:JobState>{(age is null ? "" : $"<scan:Age>{age}</scan:Age>")}</scan:JobInfo>"));
        return WriteAsync(response, Encoding.UTF8.GetBytes($"""
            <scan:ScannerStatus xmlns:scan="http://schemas.hp.com/imaging/escl/2011/05/03" xmlns:pwg="http://www.pwg.org/schemas/2010/12/sm">
              <pwg:State>{state}</pwg:State>
              <scan:AdfState>{feeder}</scan:AdfState>
              {(jobs == "" ? "" : $"<scan:Jobs>{jobs}</scan:Jobs>")}
            </scan:ScannerStatus>
            """));
    }

    private async Task ServeAsync(Func<string, int, HttpListenerResponse, Task> script)
    {
        while (true)
        {
            HttpListenerContext context;
            try
            {
                context = await _http.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                return;
            }
            var request = $"{context.Request.HttpMethod} {context.Request.Url!.AbsolutePath["/eSCL/".Length..]}";
            _requests.Enqueue(request);
            var times = Count(request);
            _ = Task.Run(() => AnswerAsync(context, script, request, times));
        }
    }

    private static async Task AnswerAsync(HttpListenerContext context, Func<string, int, HttpListenerResponse, Task> script, string request, int times)
    {
        try
        {
            await context.Request.InputStream.CopyToAsync(Stream.Null);
            await script(request, times, context.Response);
            context.Response.Close();
        }
        catch (Exception ex) when (ex is HttpListenerException or IOException or ObjectDisposedException or InvalidOperationException)
        {
            context.Response.Abort();
        }
    }
}
