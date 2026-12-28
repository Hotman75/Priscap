using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Printing.Tests;

/// <summary>A printer that behaves as badly as a test wants: the simulator is always polite.</summary>
internal sealed class ScriptedPrinter : IDisposable
{
    private readonly HttpListener _http = new();
    private readonly ConcurrentQueue<IppOperation> _operations = [];
    private int _wholeDocuments;
    private int _jobs;

    public ScriptedPrinter(Func<Exchange, Task> script)
    {
        using (var free = new TcpListener(IPAddress.Loopback, 0))
        {
            free.Start();
            Address = new($"ipp://localhost:{((IPEndPoint)free.LocalEndpoint).Port}/ipp/print");
        }
        _http.Prefixes.Add($"http://localhost:{Address.Port}/");
        _http.Start();
        _ = ServeAsync(script);
    }

    public Uri Address { get; }

    public int WholeDocuments => _wholeDocuments;

    public int Count(IppOperation operation) => _operations.Count(o => o == operation);

    public void Dispose() => _http.Close();

    public static IppAttributes Job(int id, int state, int printed = 0) => new IppAttributes()
        .Add("job-id", IppValue.Integer(id))
        .Add("job-state", IppValue.Enum(state))
        .Add("job-impressions-completed", IppValue.Integer(printed));

    private async Task ServeAsync(Func<Exchange, Task> script)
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
            _ = Task.Run(() => AnswerAsync(context, script));
        }
    }

    private async Task AnswerAsync(HttpListenerContext context, Func<Exchange, Task> script)
    {
        try
        {
            // The attributes come in one piece, before the document.
            var head = new byte[64 * 1024];
            var length = await context.Request.InputStream.ReadAsync(head);
            var message = IppReader.Read(head.AsMemory(0, length));
            _operations.Enqueue((IppOperation)message.Code);
            await script(new(this, context, message));
        }
        catch (Exception ex) when (ex is HttpListenerException or IOException or ObjectDisposedException or InvalidOperationException)
        {
            context.Response.Abort();
        }
    }

    internal sealed class Exchange(ScriptedPrinter printer, HttpListenerContext context, IppMessage message)
    {
        public IppOperation Operation => (IppOperation)message.Code;

        public IppMessage Message => message;

        /// <summary>The job in question.</summary>
        public int Job => message.Group(IppTag.OperationAttributes)["job-id"][0].AsInteger() ?? 0;

        public int NextJob() => Interlocked.Increment(ref printer._jobs);

        public async Task ReadDocumentAsync(int pause = 0)
        {
            var buffer = new byte[64 * 1024];
            while (await context.Request.InputStream.ReadAsync(buffer) > 0) await Task.Delay(pause);
            Interlocked.Increment(ref printer._wholeDocuments);
        }

        public async Task ReadSomeAsync(int length)
        {
            var buffer = new byte[16 * 1024];
            while (length > 0 && await context.Request.InputStream.ReadAsync(buffer) is var read and > 0) length -= read;
        }

        public void Cut() => context.Response.Abort();

        public void Fail(HttpStatusCode status)
        {
            context.Response.StatusCode = (int)status;
            context.Response.Close();
        }

        public Task RefuseAsync(IppStatus status) => AnswerAsync(null, status);

        public async Task AnswerAsync(IppAttributes? job, IppStatus status = IppStatus.Ok, IppAttributes? unsupported = null)
        {
            List<IppGroup> groups = [new(IppTag.OperationAttributes, new IppAttributes()
                .Add("attributes-charset", IppValue.Text(IppTag.Charset, "utf-8"))
                .Add("attributes-natural-language", IppValue.Text(IppTag.NaturalLanguage, "en")))];
            if (unsupported is not null) groups.Add(new(IppTag.UnsupportedAttributes, unsupported));
            if (job is not null) groups.Add(new(IppTag.JobAttributes, job));
            var bytes = IppWriter.Write(new(message.Version, (ushort)status, message.RequestId, groups));
            context.Response.ContentType = "application/ipp";
            context.Response.ContentLength64 = bytes.Length;
            await context.Response.OutputStream.WriteAsync(bytes);
            context.Response.Close();
        }
    }
}
