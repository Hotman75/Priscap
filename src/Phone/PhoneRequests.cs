using System.Globalization;
using System.Net;
using System.Text.Json;

namespace PrinterApp.Phone;

/// <summary>The few requests that a phone can make. Anything else does not exist.</summary>
internal sealed class PhoneRequests(string root, IPhoneDesk desk, PhoneLimits limits)
{
    /// <summary>Asked every few seconds by the page.</summary>
    public const string News = "state";

    /// <summary>A header of our own: a browser never sends it from the page of another site without asking first, and gets no answer.</summary>
    private const string NameHeader = "X-File-Name";

    private const int LongestName = 1000;

    private static readonly (string Name, string Value)[] Headers =
    [
        ("Cache-Control", "no-store"),
        ("Referrer-Policy", "no-referrer"),
        ("X-Content-Type-Options", "nosniff"),
        ("Content-Security-Policy", "default-src 'none'; script-src 'self'; style-src 'self'; font-src 'self'; img-src 'self'; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'"),
    ];

    public async Task AnswerAsync(HttpListenerRequest request, HttpListenerResponse response, CancellationToken cancellationToken)
    {
        foreach (var (name, value) in Headers) response.Headers[name] = value;
        // Windows does not mind capital letters: the secret does.
        var path = request.Url?.AbsolutePath is { } asked && asked.StartsWith(root, StringComparison.Ordinal) ? asked[root.Length..] : null;
        switch (request.HttpMethod, path)
        {
            case ("GET", News):
                await SendStateAsync(response, cancellationToken).ConfigureAwait(false);
                break;
            case ("GET", "scan.pdf"):
                await SendAsync(response, await desk.TakeScanAsync(cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
                break;
            case ("GET", { } picture) when PageOf(picture) is { } page:
                await SendAsync(response, await desk.TakePictureAsync(page, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
                break;
            case ("GET", { } part):
                await SendAsync(response, desk.FindPart(part.Length == 0 ? "index.html" : part), cancellationToken).ConfigureAwait(false);
                break;
            case ("PUT", "files"):
                response.StatusCode = (int)await ReceiveAsync(request, cancellationToken).ConfigureAwait(false);
                break;
            default:
                response.StatusCode = (int)HttpStatusCode.NotFound;
                break;
        }
    }

    /// <returns>The number in "scan-12.jpg".</returns>
    private static int? PageOf(string path) =>
        path.StartsWith("scan-", StringComparison.Ordinal) && path.EndsWith(".jpg", StringComparison.Ordinal)
        && int.TryParse(path.AsSpan(5, path.Length - 9), NumberStyles.None, CultureInfo.InvariantCulture, out var page) && page > 0 ? page : null;

    private async Task SendStateAsync(HttpListenerResponse response, CancellationToken cancellationToken)
    {
        var welcome = desk.Welcome;
        var state = JsonSerializer.SerializeToUtf8Bytes(
            new { product = welcome.Product, computer = welcome.Computer, scanPages = welcome.ScanPages, largestFile = limits.LargestFile });
        await SendAsync(response, new(new MemoryStream(state), "application/json"), cancellationToken).ConfigureAwait(false);
    }

    private static async Task SendAsync(HttpListenerResponse response, PhoneFile? file, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            response.StatusCode = (int)HttpStatusCode.NotFound;
            return;
        }
        await using var content = file.Content;
        response.ContentType = file.MediaType;
        response.ContentLength64 = content.Length;
        if (file.Name is { } name) response.Headers["Content-Disposition"] = $"attachment; filename*=UTF-8''{Uri.EscapeDataString(name)}";
        await content.CopyToAsync(response.OutputStream, cancellationToken).ConfigureAwait(false);
    }

    private async Task<HttpStatusCode> ReceiveAsync(HttpListenerRequest request, CancellationToken cancellationToken)
    {
        if (request.Headers[NameHeader] is not { Length: > 0 and <= LongestName } name) return HttpStatusCode.BadRequest;
        if (request.ContentLength64 < 0) return HttpStatusCode.LengthRequired;
        if (request.ContentLength64 > limits.LargestFile) return HttpStatusCode.RequestEntityTooLarge;
        var receipt = await desk.ReceiveAsync(Uri.UnescapeDataString(name), request.InputStream, cancellationToken).ConfigureAwait(false);
        // Refused before its end: a browser that is still sending would not read the answer.
        if (receipt == PhoneReceipt.Full) await request.InputStream.CopyToAsync(Stream.Null, cancellationToken).ConfigureAwait(false);
        return receipt switch
        {
            PhoneReceipt.Kept => HttpStatusCode.NoContent,
            PhoneReceipt.Unsupported => HttpStatusCode.UnsupportedMediaType,
            PhoneReceipt.Damaged => HttpStatusCode.UnprocessableEntity,
            _ => HttpStatusCode.InsufficientStorage,
        };
    }
}
