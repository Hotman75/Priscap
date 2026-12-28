using System.Text;

namespace PrinterApp.PrinterSim.Http;

public sealed record HttpResponse(int Status)
{
    public ReadOnlyMemory<byte> Body { get; init; }

    public string ContentType { get; init; } = "text/plain; charset=utf-8";

    public IReadOnlyList<(string Name, string Value)> Headers { get; init; } = [];

    public static HttpResponse Text(int status, string text, params IReadOnlyList<(string Name, string Value)> headers) =>
        new(status) { Body = Encoding.UTF8.GetBytes(text), Headers = headers };

    public static HttpResponse Content(string contentType, ReadOnlyMemory<byte> body) => new(200) { Body = body, ContentType = contentType };

    public static HttpResponse MethodNotAllowed(string allowed) => Text(405, "Method not allowed.", ("Allow", allowed));
}
