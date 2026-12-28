using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.WinForms;

namespace PrinterApp.WindowsShell.Web;

/// <summary>
/// Ctrl with plus, minus or zero changes the size of the interface. The web view does it by itself only
/// when all the shortcuts of a browser are allowed, such as reloading or printing the page.
/// </summary>
internal static partial class KeyboardZoom
{
    private const uint KeyToCharacter = 2;

    private static readonly double[] Steps = [0.5, 0.67, 0.75, 0.8, 0.9, 1, 1.1, 1.25, 1.5, 1.75, 2, 2.5, 3];

    public static void Attach(WebView2 view)
    {
        view.KeyDown += (_, e) =>
        {
            if (!e.Control || e.Alt || view.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled) return;
            if (Next(view.ZoomFactor, e.KeyCode) is not { } zoom) return;
            view.ZoomFactor = zoom;
            e.Handled = true;
        };
        view.ZoomFactorChanged += (_, _) => Tell(view);
        view.CoreWebView2.DOMContentLoaded += (_, _) => Tell(view);
    }

    /// <summary>The interface leaves room for the buttons of the window, which do not follow the zoom.</summary>
    private static void Tell(WebView2 view) =>
        _ = view.CoreWebView2.ExecuteScriptAsync(string.Create(CultureInfo.InvariantCulture,
            $"document.documentElement.style.setProperty('--zoom', {view.ZoomFactor})"));

    private static double? Next(double current, Keys key) => key switch
    {
        Keys.Add or Keys.Oemplus => Steps.FirstOrDefault(s => s > current + 0.01, Steps[^1]),
        Keys.Subtract or Keys.OemMinus => Smaller(current),
        Keys.D0 or Keys.NumPad0 => 1,
        // On a French keyboard, the minus sign is on the key of the digit 6.
        _ when (MapVirtualKey((uint)key, KeyToCharacter) & 0xFFFF) == '-' => Smaller(current),
        _ => null,
    };

    private static double Smaller(double current) => Steps.LastOrDefault(s => s < current - 0.01, Steps[0]);

    [LibraryImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
    private static partial uint MapVirtualKey(uint code, uint mapType);
}
