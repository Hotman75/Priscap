using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using PrinterApp.App.Hosting;
using PrinterApp.Bridge.Contract;

namespace PrinterApp.WindowsShell.Web;

/// <summary>Prepares the web view: closed to the network, connected to the core, then shows the interface.</summary>
internal static class WebHost
{
    /// <summary>Internal address. The ".example" domain never exists on the Internet.</summary>
    public const string Origin = "https://app.example";

    public static async Task StartAsync(WebView2 view, AppHost host, string browserFolder, Action stopped)
    {
        var environment = await CoreWebView2Environment.CreateAsync(null, browserFolder,
            // A crash report can hold a document: it stays on this computer.
            new CoreWebView2EnvironmentOptions { IsCustomCrashReportingEnabled = true });
        await view.EnsureCoreWebView2Async(environment);
        var web = view.CoreWebView2;
        Configure(web);
        // Applied before the page loads, otherwise the first render could use the other theme.
        ApplyTheme(web, host.Settings.Current.Theme);
        host.Settings.Changed += settings => view.Post(() => ApplyTheme(web, settings.Theme));
        NavigationGuard.Attach(web);
        new CrashRecovery(view, host.Journal, stopped).Attach();
        new ResourceServer(web, environment, host.Content, host.Journal).Attach();
        var transport = new WebViewTransport(view);
        transport.FilesDropped += host.Documents.Drop;
        host.Connect(transport);
        web.ContentLoading += (_, _) => host.InterfaceRestarted();
        KeyboardZoom.Attach(view);
        web.Navigate(Origin + "/index.html");
    }

    private static void Configure(CoreWebView2 web)
    {
        var settings = web.Settings;
        settings.IsStatusBarEnabled = false;
        settings.IsZoomControlEnabled = true;
        settings.IsPasswordAutosaveEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        settings.IsSwipeNavigationEnabled = false;
        settings.AreHostObjectsAllowed = false;
        // The bar of the interface moves the window (see "app-region" in top-bar.css).
        settings.IsNonClientRegionSupportEnabled = true;
        // Nothing to check: only the screens of the application are ever shown (see NavigationGuard and ResourceServer), and the check may send addresses out.
        settings.IsReputationCheckingRequired = false;
#if !DEBUG
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.AreDevToolsEnabled = false;
#endif
    }

    private static void ApplyTheme(CoreWebView2 web, ThemeChoice theme) =>
        web.Profile.PreferredColorScheme = theme switch
        {
            ThemeChoice.Light => CoreWebView2PreferredColorScheme.Light,
            ThemeChoice.Dark => CoreWebView2PreferredColorScheme.Dark,
            _ => CoreWebView2PreferredColorScheme.Auto,
        };
}
