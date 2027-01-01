using Microsoft.Web.WebView2.WinForms;
using PrinterApp.App.DevicePages;
using PrinterApp.Bridge.Contract;
using PrinterApp.WindowsShell.Web;

namespace PrinterApp.WindowsShell.DevicePages;

/// <summary>Lays the page of a printer over the interface, where the interface leaves room for it.</summary>
internal sealed class DevicePageView(string root, Action<Exception> report) : IDevicePageView, IDisposable
{
    private readonly DevicePageFolders _folders = new(root);
    private Form? _window;
    private WebView2? _interface;
    private DevicePageSurface? _surface;

    /// <summary>To call before the interface starts.</summary>
    public void Attach(Form window, WebView2 @interface)
    {
        (_window, _interface) = (window, @interface);
        _folders.DeleteAll();
    }

    public void Open(DevicePageTarget target) => _window?.Post(() =>
    {
        Leave();
        try
        {
            _surface = new(_window, target, _folders.Create(), report);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            report(ex);
            target.Watcher.Stopped();
            return;
        }
        _ = _surface.StartAsync();
    });

    public void Place(DevicePagePlace place) => _window?.Post(() => _surface?.Place(place.IsCovered ? null : BoundsOf(place)));

    public void Close() => _window?.Post(() =>
    {
        Leave();
        // The keyboard was perhaps in the page.
        _interface?.Focus();
    });

    public void Dispose() => Leave();

    private void Leave()
    {
        _surface?.Dispose();
        _surface = null;
    }

    private Rectangle BoundsOf(DevicePagePlace place)
    {
        var view = _interface!;
        // Told by the page itself: it knows its zoom and the screen it is on.
        var scale = Math.Clamp(place.Scale, 0.25, 10);
        var bounds = Rectangle.FromLTRB(Pixels(place.Left), Pixels(place.Top), Pixels(place.Left + place.Width), Pixels(place.Top + place.Height));
        bounds.Intersect(view.ClientRectangle);
        bounds.Offset(view.Location);
        return bounds;

        int Pixels(double length) => (int)Math.Round(Math.Clamp(length, 0, 100_000) * scale);
    }
}
