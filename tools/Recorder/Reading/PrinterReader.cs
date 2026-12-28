using System.Net.Http.Headers;
using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Recorder.Reading;

/// <summary>Asks a printer for everything it says about itself, one request at a time.</summary>
internal sealed class PrinterReader(HttpClient http, PrinterAddress printer)
{
    /// <summary>The others are of no use, and could hold something private.</summary>
    private static readonly string[] KeptHeaders =
    [
        "Server", "Content-Type", "Content-Length", "Content-Encoding", "Transfer-Encoding", "Location", "Cache-Control", "Pragma",
        "Allow", "WWW-Authenticate", "Connection", "Upgrade", "Accept-Encoding", "Retry-After",
    ];

    public async Task<IReadOnlyList<Answer>> ReadAsync(IEnumerable<string> otherPaths, CancellationToken cancel)
    {
        var answers = new List<Answer> { await ReadAttributesAsync(cancel) };
        foreach (var path in RecordedPaths.Web.Union(otherPaths))
            answers.Add(await SendAsync(HttpMethod.Get, printer.HttpPort, path, null, cancel));
        foreach (var path in RecordedPaths.Scanner)
            answers.Add(await SendAsync(HttpMethod.Get, printer.ScannerPort, path, null, cancel));
        return answers;
    }

    private async Task<Answer> ReadAttributesAsync(CancellationToken cancel)
    {
        var attributes = new IppAttributes()
            .Add("attributes-charset", IppValue.Text(IppTag.Charset, "utf-8"))
            .Add("attributes-natural-language", IppValue.Text(IppTag.NaturalLanguage, "en"))
            .Add("printer-uri", IppValue.Text(IppTag.Uri, new UriBuilder(printer.Uri(printer.IppPort, PrinterAddress.IppPath)) { Scheme = "ipp" }.Uri.ToString()))
            .Add("requested-attributes", IppValue.Keyword("all"), IppValue.Keyword("media-col-database"));
        var request = IppWriter.Write(new(new(2, 0), (ushort)IppOperation.GetPrinterAttributes, 1, [new(IppTag.OperationAttributes, attributes)]));
        using var content = new ByteArrayContent(request);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/ipp");
        return await SendAsync(HttpMethod.Post, printer.IppPort, PrinterAddress.IppPath, content, cancel);
    }

    private async Task<Answer> SendAsync(HttpMethod method, int port, string path, HttpContent? content, CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(method, printer.Uri(port, path)) { Content = content };
        try
        {
            using var response = await http.SendAsync(request, cancel);
            var body = await response.Content.ReadAsByteArrayAsync(cancel);
            var headers = Headers(response);
            var problem = Unreadable(method, response, body);
            return new(method.Method, port, path, (int)response.StatusCode, headers, problem is null && body.Length > 0 ? body : null, problem);
        }
        catch (HttpRequestException ex)
        {
            return new(method.Method, port, path, null, new Dictionary<string, string>(), null, $"No answer: {ex.HttpRequestError}"); // the message holds the address
        }
        catch (TaskCanceledException) when (!cancel.IsCancellationRequested)
        {
            return new(method.Method, port, path, null, new Dictionary<string, string>(), null, "No answer: too long");
        }
    }

    /// <summary>What cannot be read cannot be anonymised.</summary>
    private static string? Unreadable(HttpMethod method, HttpResponseMessage response, byte[] body)
    {
        if (response.Content.Headers.ContentEncoding.Count > 0) return "Body not kept: compressed";
        if (method == HttpMethod.Get) return body.Contains((byte)0) ? "Body not kept: not a text" : null;
        // Some printers do not say the type: the content then tells whether it is IPP.
        var hasType = response.Content.Headers.NonValidated.Contains("Content-Type");
        if (hasType && response.Content.Headers.ContentType?.MediaType != "application/ipp") return "Body not kept: not IPP";
        try
        {
            IppFields.Read(body);
            return null;
        }
        catch (IppFormatException)
        {
            return "Body not kept: damaged IPP";
        }
    }

    private static Dictionary<string, string> Headers(HttpResponseMessage response) =>
        response.Headers.NonValidated.Concat(response.Content.Headers.NonValidated)
            .Where(h => KeptHeaders.Contains(h.Key, StringComparer.OrdinalIgnoreCase))
            .ToDictionary(h => h.Key, h => string.Join(", ", h.Value));
}
