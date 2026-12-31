using System.Net;
using System.Security.Cryptography;

namespace PrinterApp.Phone;

/// <summary>
/// Answers a phone of the same network, for as long as it is open. Its address holds a secret drawn each
/// time: without it, Windows itself refuses the request, and the app does not even hear of it.
/// </summary>
public sealed class PhoneServer : IDisposable
{
    private const int MostFailures = 20;

    private readonly HttpListener _listener;
    private readonly PhoneRequests _requests;
    private readonly SemaphoreSlim _places;
    private readonly Func<IPAddress, IPAddress, bool> _isNear;
    private readonly Action<Exception> _report;
    private readonly CancellationTokenSource _closing = new();
    private long _lastRequest = Environment.TickCount64;
    private int _underWay;
    private volatile bool _isAnswering = true;

    /// <summary>Of the page, after the name of the computer. Holds the secret: never to be written in a journal.</summary>
    public string Path { get; }

    /// <summary>False once Windows does not pass the requests on any more.</summary>
    public bool IsAnswering => _isAnswering;

    /// <summary>For how long nobody has done anything on a phone. A page left open asks for news by itself: that does not count.</summary>
    public TimeSpan Silence => Volatile.Read(ref _underWay) > 0 ? TimeSpan.Zero : TimeSpan.FromMilliseconds(Environment.TickCount64 - Interlocked.Read(ref _lastRequest));

    private PhoneServer(HttpListener listener, string path, IPhoneDesk desk, PhoneLimits limits, Func<IPAddress, IPAddress, bool> isNear, Action<Exception> report)
    {
        (_listener, Path, _isNear, _report) = (listener, path, isNear, report);
        _requests = new(path, desk, limits);
        _places = new(limits.MostAtOnce);
    }

    /// <param name="isNear">Whether to answer, from the address of the phone and the one it asked.</param>
    /// <returns>Null when Windows, or another program, does not let the app answer there.</returns>
    public static PhoneServer? Open(PhoneDoor door, IPhoneDesk desk, PhoneLimits limits, Func<IPAddress, IPAddress, bool> isNear, Action<Exception> report)
    {
        ArgumentNullException.ThrowIfNull(door);
        ArgumentNullException.ThrowIfNull(limits);
        var path = $"{door.Folder}{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16))}/";
        var listener = new HttpListener { IgnoreWriteExceptions = true };
        try
        {
            listener.Prefixes.Add($"http://{door.Host}:{door.Port}{path}");
            listener.Start();
        }
        catch (HttpListenerException)
        {
            listener.Close();
            return null;
        }
        var server = new PhoneServer(listener, path, desk, limits, isNear, report);
        _ = server.ListenAsync();
        return server;
    }

    private async Task ListenAsync()
    {
        var failures = 0;
        while (!_closing.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync().ConfigureAwait(false);
                failures = 0;
            }
            catch (HttpListenerException) when (!_closing.IsCancellationRequested && _listener.IsListening && ++failures < MostFailures)
            {
                // A phone that left in the middle of its request must not close the door to the others.
                continue;
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                _isAnswering = false;
                if (!_closing.IsCancellationRequested) _report(ex);
                return;
            }
            _ = Task.Run(() => AnswerAsync(context));
        }
    }

    private async Task AnswerAsync(HttpListenerContext context)
    {
        if (!_isNear(context.Request.RemoteEndPoint.Address, context.Request.LocalEndPoint.Address))
        {
            Give(() => context.Response.StatusCode = (int)HttpStatusCode.Forbidden);
            Give(context.Response.Close);
            return;
        }
        var hasPlace = false;
        var isNews = context.Request.Url?.AbsolutePath == Path + PhoneRequests.News;
        if (!isNews) Interlocked.Increment(ref _underWay);
        try
        {
            _closing.Token.ThrowIfCancellationRequested();
            hasPlace = _places.Wait(0);
            if (hasPlace) await _requests.AnswerAsync(context.Request, context.Response, _closing.Token).ConfigureAwait(false);
            else context.Response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
        }
        catch (Exception ex) when (_closing.IsCancellationRequested || ex is HttpListenerException or OperationCanceledException)
        {
            // The phone is gone, or the screen was closed.
            Give(context.Response.Abort);
        }
        catch (Exception ex)
        {
            _report(ex);
            Give(() => context.Response.StatusCode = (int)HttpStatusCode.InternalServerError);
        }
        finally
        {
            // A long transfer counts until its end.
            if (!isNews)
            {
                Interlocked.Exchange(ref _lastRequest, Environment.TickCount64);
                Interlocked.Decrement(ref _underWay);
            }
            if (hasPlace) _places.Release();
            Give(context.Response.Close);
        }
    }

    /// <summary>The answer may already be gone, with the phone or with the server.</summary>
    private static void Give(Action answer)
    {
        try
        {
            answer();
        }
        catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException)
        {
        }
    }

    /// <summary>Stops at once, even in the middle of a file.</summary>
    public void Dispose()
    {
        if (_closing.IsCancellationRequested) return;
        _closing.Cancel();
        // Not Stop, which lets the requests under way go on.
        _listener.Abort();
    }
}
