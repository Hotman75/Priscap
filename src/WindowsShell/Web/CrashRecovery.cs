using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using PrinterApp.Storage.Journal;

namespace PrinterApp.WindowsShell.Web;

/// <summary>The interface runs in other processes: when one stops, the window must not stay blank.</summary>
/// <param name="stopped">Called when the interface cannot come back by itself.</param>
internal sealed class CrashRecovery(WebView2 view, LocalJournal journal, Action stopped)
{
    private static readonly TimeSpan TooSoon = TimeSpan.FromSeconds(30);

    private long? _lastReload;

    public void Attach() => view.CoreWebView2.ProcessFailed += (_, e) =>
    {
        journal.Failure($"Web view process stopped: {e.ProcessFailedKind}, {e.Reason}, code {e.ExitCode}");
        switch (e.ProcessFailedKind)
        {
            case CoreWebView2ProcessFailedKind.BrowserProcessExited:
                view.Post(stopped);
                break;
            case CoreWebView2ProcessFailedKind.RenderProcessExited:
                view.Post(Recover);
                break;
            // The web view restarts its other processes by itself.
        }
    };

    private void Recover()
    {
        // An interface that stops again at once would reload forever.
        if (_lastReload is { } last && TimeProvider.System.GetElapsedTime(last) < TooSoon)
        {
            stopped();
            return;
        }
        _lastReload = TimeProvider.System.GetTimestamp();
        view.CoreWebView2.Reload();
    }
}
