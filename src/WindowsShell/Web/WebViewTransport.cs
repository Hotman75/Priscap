using Microsoft.Web.WebView2.WinForms;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.WindowsShell.Web;

/// <summary>Carries the bridge messages through the web view.</summary>
internal sealed class WebViewTransport : IBridgeTransport
{
    private readonly WebView2 _view;

    public event Action<string>? Received;

    public WebViewTransport(WebView2 view)
    {
        _view = view;
        view.CoreWebView2.WebMessageReceived += (_, e) =>
        {
            if (NavigationGuard.IsInternal(e.Source)) Received?.Invoke(e.WebMessageAsJson);
        };
    }

    public void Send(string json) => _view.Post(() => _view.CoreWebView2?.PostWebMessageAsJson(json));
}
