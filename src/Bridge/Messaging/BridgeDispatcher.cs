using System.Collections.Concurrent;
using System.Text.Json;
using PrinterApp.Bridge.Contract;

namespace PrinterApp.Bridge.Messaging;

/// <summary>Runs the commands received from the interface and sends back answers and events.</summary>
public sealed class BridgeDispatcher : IDisposable
{
    /// <summary>Time left to a command to finish what it writes when the app closes.</summary>
    private static readonly TimeSpan LastMoment = TimeSpan.FromSeconds(2);

    private readonly IBridgeTransport _transport;
    private readonly Action<Exception> _reportUnexpected;
    private readonly Dictionary<string, Func<JsonElement?, CancellationToken, Task<object>>> _handlers = [];
    private readonly ConcurrentDictionary<int, CancellationTokenSource> _running = new();
    private readonly ConcurrentDictionary<Task, bool> _unfinished = new();
    private bool _started;

    /// <param name="reportUnexpected">Receives the failures the interface only sees as "unexpected".</param>
    public BridgeDispatcher(IBridgeTransport transport, Action<Exception> reportUnexpected)
    {
        _transport = transport;
        _reportUnexpected = reportUnexpected;
    }

    /// <summary>Registers a command. All of them must be registered before <see cref="Start"/>.</summary>
    public void Handle<TRequest, TResponse>(
        Command<TRequest, TResponse> command, Func<TRequest, CancellationToken, Task<TResponse>> handler)
        where TRequest : notnull
        where TResponse : notnull
    {
        if (_started) throw new InvalidOperationException("Commands must be registered before the bridge starts.");
        _handlers.Add(command.Name, async (data, cancel) => await handler(Read<TRequest>(data), cancel));
    }

    public void Start()
    {
        var missing = BridgeContract.Commands.Select(c => c.Name).Except(_handlers.Keys).ToList();
        if (missing.Count > 0)
            throw new InvalidOperationException($"No handler for: {string.Join(", ", missing)}");
        _started = true;
        _transport.Received += OnReceived;
    }

    public void Publish<TData>(Event<TData> descriptor, TData data) where TData : notnull =>
        Send(new EventMessage(descriptor.Name, data));

    /// <summary>To call when the interface starts again: nobody waits for the previous answers any more.</summary>
    public void CancelAll()
    {
        foreach (var id in _running.Keys) Cancel(id);
    }

    public void Dispose()
    {
        _transport.Received -= OnReceived;
        CancelAll();
        // A choice made just before closing is still being written.
        Task.WhenAll(_unfinished.Keys).Wait(LastMoment);
    }

    private void OnReceived(string json)
    {
        IncomingMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<IncomingMessage>(json, BridgeJson.Options);
        }
        catch (JsonException ex)
        {
            // Without a readable identifier there is nobody to answer.
            _reportUnexpected(ex);
            return;
        }
        if (message is null) return;
        if (message.Kind == IncomingKind.Cancel) Cancel(message.Id);
        else Begin(message);
    }

    private void Begin(IncomingMessage message)
    {
        var source = new CancellationTokenSource();
        if (!_running.TryAdd(message.Id, source))
        {
            source.Dispose();
            _reportUnexpected(new InvalidOperationException($"Request {message.Id} is already running."));
            return;
        }
        // Off the caller's thread: a slow command must not freeze the window.
        var task = new Task<Task>(() => RunAsync(message, source));
        var whole = task.Unwrap();
        _unfinished[whole] = true;
        whole.ContinueWith(done => _unfinished.TryRemove(done, out _), TaskScheduler.Default);
        task.Start(TaskScheduler.Default);
    }

    private async Task RunAsync(IncomingMessage message, CancellationTokenSource source)
    {
        object answer;
        try
        {
            if (message.Name is null || !_handlers.TryGetValue(message.Name, out var handler))
                throw new BridgeException(BridgeErrorCodes.UnknownCommand);
            answer = new SuccessMessage(message.Id, await handler(message.Data, source.Token));
        }
        catch (BridgeException ex)
        {
            answer = Failure(message.Id, ex.Code, ex.Parameters);
            if (ex.InnerException is not null) _reportUnexpected(ex);
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested)
        {
            answer = Failure(message.Id, BridgeErrorCodes.Canceled);
        }
        catch (Exception ex)
        {
            // The details stay on this side: they may hold a path or an address.
            _reportUnexpected(ex);
            answer = Failure(message.Id, BridgeErrorCodes.Unexpected);
        }
        // Whoever removes the source owns it: a source is never cancelled after being disposed.
        if (_running.TryRemove(message.Id, out _)) source.Dispose();
        try
        {
            Send(answer);
        }
        catch (Exception ex)
        {
            _reportUnexpected(ex);
        }
    }

    private void Cancel(int id)
    {
        if (_running.TryRemove(id, out var source)) source.Cancel();
    }

    private static FailureMessage Failure(int id, string code, IReadOnlyDictionary<string, string>? parameters = null) =>
        new(id, new ErrorBody(code, parameters ?? new Dictionary<string, string>()));

    private static T Read<T>(JsonElement? data) where T : notnull
    {
        try
        {
            return data is { } value && value.Deserialize<T>(BridgeJson.Options) is { } request
                ? request
                : throw new BridgeException(BridgeErrorCodes.InvalidRequest);
        }
        catch (JsonException ex)
        {
            throw new BridgeException(BridgeErrorCodes.InvalidRequest, inner: ex);
        }
    }

    private void Send(object message) =>
        _transport.Send(JsonSerializer.Serialize(message, message.GetType(), BridgeJson.Options));
}
