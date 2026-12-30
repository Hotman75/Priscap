using System.Diagnostics;
using PrinterApp.App.Troubleshooting;

namespace PrinterApp.WindowsShell;

/// <summary>Opens pages of the web outside of the app, in the default browser of Windows.</summary>
internal sealed class SystemBrowser : ISystemBrowser
{
    public void Open(Uri page)
    {
        // Windows would start any program for another kind of address.
        if (page.Scheme != Uri.UriSchemeHttps) throw new ArgumentException("Only secure pages are opened.", nameof(page));
        using var _ = Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true });
    }
}
