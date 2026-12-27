using System.Text.Json;

namespace PrinterApp.Bridge.Messaging;

internal enum IncomingKind { Request, Cancel }

internal sealed record IncomingMessage(IncomingKind Kind, int Id, string? Name = null, JsonElement? Data = null);

internal sealed record SuccessMessage(int Id, object Data)
{
    public string Kind => "response";

    public bool Ok => true;
}

internal sealed record FailureMessage(int Id, ErrorBody Error)
{
    public string Kind => "response";

    public bool Ok => false;
}

internal sealed record ErrorBody(string Code, IReadOnlyDictionary<string, string> Parameters);

internal sealed record EventMessage(string Name, object Data)
{
    public string Kind => "event";
}
