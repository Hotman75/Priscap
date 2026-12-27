namespace PrinterApp.Bridge.Messaging;

/// <summary>Carries JSON messages to and from the interface.</summary>
public interface IBridgeTransport
{
    event Action<string> Received;

    /// <summary>Can be called from any thread.</summary>
    void Send(string json);
}
