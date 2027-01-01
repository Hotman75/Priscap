using System.Runtime.InteropServices;

namespace PrinterApp.WindowsShell.Window;

/// <summary>
/// Lets the interface draw its own bar where Windows draws a title. The window keeps its shadow, its snapping, its system
/// menu and its shortcuts: only the title is given to the content.
/// </summary>
internal sealed partial class TitleBar
{
    /// <summary>The bar of the interface, with the strip above it (see top-bar.css).</summary>
    private const int BarHeight = 58;

    /// <summary>A strip of the window stays free above the web view, to resize from the top.</summary>
    private const int StripHeight = 4;

    private const int NcCalcSize = 0x83;
    private const int NcHitTest = 0x84;

    private const int HitClient = 1;
    private const int HitCaption = 2;
    private const int HitTop = 12;
    private const int HitTopLeft = 13;
    private const int HitTopRight = 14;

    private readonly Form _window;
    private readonly CaptionButtons _buttons;
    private double _zoom = 1;

    public TitleBar(Form window, CaptionButtons buttons)
    {
        _window = window;
        _buttons = buttons;
        _buttons.Used += Run;
        _buttons.EdgeAt = EdgeAt;
        window.Controls.Add(_buttons);
        window.Resize += (_, _) => Arrange();
        window.DpiChanged += (_, _) => Arrange();
        window.Activated += (_, _) => _buttons.Redraw();
        window.Deactivate += (_, _) => _buttons.Redraw();
    }

    private bool IsMaximized => _window.WindowState == FormWindowState.Maximized;

    /// <summary>The bar grows with the zoom of the interface, the buttons follow it.</summary>
    public void Follow(double zoom)
    {
        _zoom = zoom;
        Arrange();
    }

    public void Arrange()
    {
        if (!_window.IsHandleCreated || _window.WindowState == FormWindowState.Minimized) return;
        var strip = IsMaximized ? 0 : _window.LogicalToDeviceUnits(StripHeight);
        _window.Padding = new Padding(0, strip, 0, 0);
        var width = _window.LogicalToDeviceUnits(CaptionButtons.LogicalWidth);
        var height = (int)Math.Round(_window.LogicalToDeviceUnits(BarHeight - StripHeight) * _zoom);
        // The buttons cover the strip too: lit, they touch the top of the window.
        _buttons.Strip = strip;
        _buttons.Bounds = new Rectangle(_window.ClientSize.Width - width, 0, width, strip + height);
        _buttons.BringToFront();
        _buttons.Redraw();
    }

    /// <summary>Asks Windows to measure the window again, now without a title.</summary>
    public void Remove() => SetWindowPos(_window.Handle, 0, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020);

    /// <summary>True when the message is answered here. <paramref name="normal"/> is the usual answer of the window.</summary>
    public bool Handle(ref Message message, Normal normal)
    {
        switch (message.Msg)
        {
            case NcCalcSize when message.WParam != 0:
                GiveTitleToContent(ref message, normal);
                return true;
            case NcHitTest:
                normal(ref message);
                if (message.Result == HitClient) message.Result = Hit(ScreenPoint.Of(message.LParam));
                return true;
            default:
                return false;
        }
    }

    public delegate void Normal(ref Message message);

    private void GiveTitleToContent(ref Message message, Normal normal)
    {
        // Where the window is about to be, maybe on another screen than now.
        var proposed = Rectangle.FromLTRB(Marshal.ReadInt32(message.LParam), Marshal.ReadInt32(message.LParam, 4), Marshal.ReadInt32(message.LParam, 8), Marshal.ReadInt32(message.LParam, 12));
        normal(ref message);
        // A maximized window goes past the screen by the thickness of its border.
        var border = IsZoomed(_window.Handle) ? GetSystemMetricsForDpi(33, _window.DeviceDpi) + GetSystemMetricsForDpi(92, _window.DeviceDpi) : 0;
        Marshal.WriteInt32(message.LParam, 4, proposed.Top + border);
        if (border > 0) HiddenTaskbar.LeaveRoom(proposed, message.LParam);
    }

    private int Hit(Point onScreen)
    {
        if (EdgeAt(onScreen) is { } edge) return edge;
        // Seen only while the interface does not cover the window yet.
        return _window.PointToClient(onScreen).Y < _window.LogicalToDeviceUnits(BarHeight) ? HitCaption : HitClient;
    }

    /// <summary>The side of the window to resize from this place, if any.</summary>
    private int? EdgeAt(Point onScreen)
    {
        var point = _window.PointToClient(onScreen);
        if (IsMaximized || point.Y >= _window.LogicalToDeviceUnits(StripHeight)) return null;
        var corner = _window.LogicalToDeviceUnits(12);
        return point.X < corner ? HitTopLeft : point.X >= _window.ClientSize.Width - corner ? HitTopRight : HitTop;
    }

    private void Run(CaptionPlace button)
    {
        switch (button)
        {
            case CaptionPlace.Minimize:
                _window.WindowState = FormWindowState.Minimized;
                break;
            case CaptionPlace.Maximize:
                _window.WindowState = IsMaximized ? FormWindowState.Normal : FormWindowState.Maximized;
                break;
            default:
                _window.Close();
                break;
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsZoomed(nint window);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetricsForDpi(int index, int dpi);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
