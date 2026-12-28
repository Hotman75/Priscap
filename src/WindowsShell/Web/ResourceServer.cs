using Microsoft.Web.WebView2.Core;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Storage.Journal;

namespace PrinterApp.WindowsShell.Web;

/// <summary>
/// Answers every request of the web view from memory: the embedded interface and what the core published.
/// Any other address is refused, so the interface has no access to the network.
/// </summary>
internal sealed class ResourceServer(
    CoreWebView2 web, CoreWebView2Environment environment, ContentStore content, LocalJournal journal)
{
    private const string Policy =
        "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self' blob: data:; font-src 'self'; "
        + "connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

    public void Attach()
    {
        web.AddWebResourceRequestedFilter(
            "*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        web.WebResourceRequested += OnRequested;
    }

    private async void OnRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        using var deferral = e.GetDeferral();
        try
        {
            if (!NavigationGuard.IsInternal(e.Request.Uri))
            {
                e.Response = Refuse(403, "Forbidden");
                return;
            }
            var path = new Uri(e.Request.Uri).AbsolutePath;
            // Opening can read a disk or build an image: not on the window's thread.
            var item = await Task.Run(() => Open(path));
            e.Response = item is null ? Refuse(404, "Not Found") : Serve(item.Value.Body, item.Value.MediaType);
        }
        catch (BridgeException ex) when (ex.Code is BridgeErrorCodes.Canceled or BridgeErrorCodes.DocumentGone)
        {
            // The page asked for a newer preview, or closed the document, meanwhile: not a failure.
            e.Response = Refuse(404, "Not Found");
        }
        catch (Exception ex)
        {
            journal.Failure(ex);
            e.Response = Refuse(500, "Error");
        }
    }

    private (Stream Body, string MediaType)? Open(string path)
    {
        if (path.StartsWith(ContentStore.Prefix, StringComparison.Ordinal))
            return content.Find(path) is { } item ? (item.Open(), item.MediaType) : null;
        return Resources.Open("ui" + path) is { } file ? (file, MediaTypeOf(path)) : null;
    }

    private CoreWebView2WebResourceResponse Serve(Stream body, string mediaType) =>
        environment.CreateWebResourceResponse(body, 200, "OK",
            $"Content-Type: {mediaType}\r\nContent-Security-Policy: {Policy}\r\n"
            + "X-Content-Type-Options: nosniff\r\nCache-Control: no-store");

    private CoreWebView2WebResourceResponse Refuse(int status, string reason) =>
        environment.CreateWebResourceResponse(null, status, reason, "Cache-Control: no-store");

    private static string MediaTypeOf(string path) => Path.GetExtension(path) switch
    {
        ".html" => "text/html; charset=utf-8",
        ".js" => "text/javascript; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        ".svg" => "image/svg+xml",
        ".png" => "image/png",
        ".woff2" => "font/woff2",
        ".txt" => "text/plain; charset=utf-8",
        _ => "application/octet-stream",
    };
}
