using Microsoft.Web.WebView2.Core;

namespace PrinterApp.WindowsShell.Web;

/// <summary>The view shows the interface and nothing else: no other page, window, download or permission.</summary>
internal static class NavigationGuard
{
    public static void Attach(CoreWebView2 web)
    {
        web.NavigationStarting += (_, e) => e.Cancel = !IsInternal(e.Uri);
        web.FrameNavigationStarting += (_, e) => e.Cancel = true;
        web.NewWindowRequested += (_, e) => e.Handled = true;
        web.DownloadStarting += (_, e) => e.Cancel = true;
        web.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
    }

    public static bool IsInternal(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && uri.GetLeftPart(UriPartial.Authority) == WebHost.Origin;
}
