using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using PrinterApp.App.DevicePages;
using PrinterApp.Bridge.Contract;

namespace PrinterApp.WindowsShell.DevicePages;

/// <summary>
/// One page of a printer, in a browser of its own: no link with the interface, no file, no memory,
/// and no other address than those of the printer.
/// </summary>
internal sealed class DevicePageSurface : IDisposable
{
    private readonly DevicePageTarget _target;
    private readonly DevicePageReach _reach;
    private readonly string _folder;
    private readonly Action<Exception> _report;
    private readonly WebView2 _view = new() { Visible = false, BackColor = Color.White, DefaultBackgroundColor = Color.White, AllowExternalDrop = false };
    /// <summary>Where the page is going.</summary>
    private string _next = "";
    /// <summary>The one under way, 0 once it was given up.</summary>
    private ulong _navigation;
    private bool _isShown, _isTold, _isUnverified, _hasReturned, _isPlaced, _isStarting, _isDisposed, _isEnded;

    public DevicePageSurface(Control window, DevicePageTarget target, string folder, Action<Exception> report)
    {
        (_target, _folder, _report) = (target, folder, report);
        _reach = new(target.Hosts);
        window.Controls.Add(_view);
        _view.BringToFront();
    }

    public async Task StartAsync()
    {
        _isStarting = true;
        try
        {
            var environment = await CoreWebView2Environment.CreateAsync(null, _folder, new CoreWebView2EnvironmentOptions
            {
                // A crash report can hold what was typed: it stays on this computer.
                IsCustomCrashReportingEnabled = true,
                AdditionalBrowserArguments = _reach.BrowserArguments,
            });
            if (_isDisposed) return;
            var options = environment.CreateCoreWebView2ControllerOptions();
            options.IsInPrivateModeEnabled = true;
            await _view.EnsureCoreWebView2Async(environment, options);
            if (_isDisposed) return;
            var web = _view.CoreWebView2;
            Configure(web);
            Guard(web, environment);
            Follow(web);
            await web.AddScriptToExecuteOnDocumentCreatedAsync(DevicePageScript.Source);
            if (_isDisposed) return;
            web.Navigate(_target.Address.AbsoluteUri);
        }
        catch (Exception ex)
        {
            // Left while it was starting: nobody is left to tell.
            if (_isDisposed) return;
            _report(ex);
            Hide();
            _target.Watcher.Stopped();
        }
        finally
        {
            _isStarting = false;
            if (_isDisposed) End();
        }
    }

    /// <param name="bounds">Null when something lies over the place.</param>
    public void Place(Rectangle? bounds)
    {
        _isPlaced = bounds is { Width: > 0, Height: > 0 };
        if (_isPlaced) _view.Bounds = bounds!.Value;
        Arrange();
    }

    public void Dispose()
    {
        _isDisposed = true;
        // Taken away while it starts, its browser would stay behind with nobody to close it.
        if (_isStarting) _view.Visible = false;
        else End();
    }

    private void End()
    {
        if (_isEnded) return;
        _isEnded = true;
        // Looked for while the browser is surely there: its end is waited for, no event tells it once the view is gone.
        var browser = BrowserOf(_view);
        _view.Dispose();
        _ = DevicePageFolders.DeleteAfterAsync(browser, _folder);
    }

    /// <returns>Null when it never started, or is already gone.</returns>
    private static Process? BrowserOf(WebView2 view)
    {
        try
        {
            return view.CoreWebView2 is { } web ? Process.GetProcessById((int)web.BrowserProcessId) : null;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or COMException)
        {
            return null;
        }
    }

    private static void Configure(CoreWebView2 web)
    {
        var settings = web.Settings;
        settings.IsStatusBarEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        settings.IsSwipeNavigationEnabled = false;
        settings.AreHostObjectsAllowed = false;
        settings.IsWebMessageEnabled = false;
        // A document shown by the page is not a way to the files of this computer, nor to the print window of the system.
        settings.HiddenPdfToolbarItems = CoreWebView2PdfToolbarItems.Save | CoreWebView2PdfToolbarItems.SaveAs | CoreWebView2PdfToolbarItems.Print;
        // The check may send the addresses of the printer out.
        settings.IsReputationCheckingRequired = false;
        // These pages are made for a white background.
        web.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Light;
#if !DEBUG
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.AreDevToolsEnabled = false;
#endif
    }

    private void Guard(CoreWebView2 web, CoreWebView2Environment environment)
    {
        web.NavigationStarting += (_, e) =>
        {
            if (_reach.CanShow(e.Uri))
            {
                (_next, _navigation, _isTold, _isUnverified) = (e.Uri, e.NavigationId, false, false);
                return;
            }
            e.Cancel = true;
            if (e.NavigationId == _navigation) _navigation = 0;
            if (e.IsRedirected && !_isShown && !_hasReturned && ByAddress(e.Uri) is { } address)
            {
                // Many printers send to the name they give themselves, which this network may not know.
                _hasReturned = true;
                _view.BeginInvoke(() =>
                {
                    if (!_isDisposed) web.Navigate(address);
                });
                return;
            }
            _target.Watcher.Refused(DevicePageRefusal.Link);
        };
        web.FrameNavigationStarting += (_, e) => e.Cancel = !_reach.CanFrame(e.Uri);
        web.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            // Filled by a script afterwards: there is nothing to show.
            if (e.Uri is "" or "about:blank") return;
            // There is one place to show a page.
            if (_reach.CanShow(e.Uri)) web.Navigate(e.Uri);
            else if (e.IsUserInitiated) _target.Watcher.Refused(DevicePageRefusal.Link);
        };
        web.DownloadStarting += (_, e) =>
        {
            (e.Cancel, e.Handled) = (true, true);
            _navigation = 0;
            _target.Watcher.Refused(DevicePageRefusal.Download);
        };
        web.LaunchingExternalUriScheme += (_, e) => e.Cancel = true;
        web.ScreenCaptureStarting += (_, e) => (e.Cancel, e.Handled) = (true, true);
        web.SaveFileSecurityCheckStarting += (_, e) => e.CancelSave = true;
        web.PermissionRequested += (_, e) => (e.State, e.Handled) = (CoreWebView2PermissionState.Deny, true);
        web.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        web.WebResourceRequested += (_, e) =>
        {
            if (!_reach.CanLoad(e.Request.Uri)) e.Response = environment.CreateWebResourceResponse(null, 403, "Forbidden", "");
        };
    }

    private void Follow(CoreWebView2 web)
    {
        web.ServerCertificateErrorDetected += (_, e) =>
        {
            var fingerprint = e.ServerCertificate.ToX509Certificate2().GetCertHashString(HashAlgorithmName.SHA256).ToLowerInvariant();
            if (_target.Watcher.IsTrusted(fingerprint))
            {
                e.Action = CoreWebView2ServerCertificateErrorAction.AlwaysAllow;
                return;
            }
            e.Action = CoreWebView2ServerCertificateErrorAction.Cancel;
            // What the page is made of may have another certificate: it is only left out.
            if (WithoutFragment(e.RequestUri) != WithoutFragment(_next)) return;
            _isUnverified = true;
            Hide();
            _target.Watcher.Unverified(fingerprint);
        };
        // A page of a printer can take long to be complete, and is of use before.
        web.ContentLoading += (_, e) =>
        {
            if (e.NavigationId == _navigation && !e.IsErrorPage) Reveal(web.Source);
        };
        // The browser asks for the password over the page: hidden, nobody could answer.
        web.BasicAuthenticationRequested += (_, _) =>
        {
            if (_navigation != 0) Reveal(_next);
        };
        web.SourceChanged += (_, e) =>
        {
            if (!e.IsNewDocument && _isShown) _target.Watcher.Shown(new Uri(web.Source));
        };
        web.NavigationCompleted += (_, e) =>
        {
            if (e.NavigationId != _navigation) return;
            // An answer that says no is still a page of the printer.
            if (e.IsSuccess || e.HttpStatusCode > 0) Reveal(web.Source);
            else if (e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled && !_isUnverified)
            {
                Hide();
                _target.Watcher.Failed();
            }
        };
        web.ProcessFailed += (_, e) =>
        {
            if (e.ProcessFailedKind is not (CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited)) return;
            Hide();
            _target.Watcher.Stopped();
        };
    }

    private void Reveal(string address)
    {
        _isShown = true;
        Arrange();
        if (_isTold) return;
        _isTold = true;
        _target.Watcher.Shown(new Uri(address));
    }

    private void Hide()
    {
        _isShown = false;
        Arrange();
    }

    private void Arrange()
    {
        if (!_isDisposed) _view.Visible = _isShown && _isPlaced;
    }

    /// <summary>The same page, asked to the address that answered.</summary>
    private string? ByAddress(string wanted) =>
        Uri.TryCreate(wanted, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? new UriBuilder(uri) { Host = _target.Address.Host }.Uri.AbsoluteUri
            : null;

    private static string WithoutFragment(string address) => address.Split('#')[0];
}
