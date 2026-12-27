using System.Text.Json;
using System.Threading.Channels;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.Bridge.Tests;

/// <summary>Plays the interface: sends raw JSON and reads the answers.</summary>
internal sealed class FakeTransport : IBridgeTransport
{
    private readonly Channel<string> _sent = Channel.CreateUnbounded<string>();

    public event Action<string>? Received;

    public void Send(string json) => _sent.Writer.TryWrite(json);

    public void Receive(string json) => Received?.Invoke(json);

    public async Task<JsonElement> NextAsync()
    {
        var json = await _sent.Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask()
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        return JsonDocument.Parse(json).RootElement;
    }

    public bool IsSilent => !_sent.Reader.TryPeek(out _);
}
