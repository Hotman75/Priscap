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
    private const int NcMouseMove = 0xA0;
    private const int NcLeftDown = 0xA1;
    private const int NcLeftUp = 0xA2;
    private const int NcLeftDoubleClick = 0xA3;
    private const int NcMouseLeave = 0x2A2;

    private const int HitClient = 1;
    private const int HitCaption = 2;
    private const int HitTop = 12;
    private const int HitTopLeft = 13;
    private const int HitTopRight = 14;

    private readonly Form _window;
    private double _zoom = 1;

    public TitleBar(Form window)
    {
        _window = window;
        window.Controls.Add(Buttons);
        window.Resize += (_, _) => Arrange();
        window.DpiChanged += (_, _) => Arrange();
        window.Activated += (_, _) => Buttons.Invalidate();
        window.Deactivate += (_, _) => Buttons.Invalidate();
    }

    public CaptionButtons Buttons { get; } = new();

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
        Buttons.Bounds = new Rectangle(_window.ClientSize.Width - width, strip, width, height);
        Buttons.BringToFront();
        Buttons.Invalidate();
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
                if (message.Result == HitClient) message.Result = Hit(PointOf(message.LParam));
                return true;
            case NcMouseMove:
                Buttons.Hover((int)message.WParam);
                TrackLeave();
                return false;
            case NcMouseLeave:
                Buttons.Hover(0);
                return false;
            case NcLeftDown or NcLeftDoubleClick when CaptionButtons.Has((int)message.WParam):
                // The usual answer would draw the buttons of an older Windows.
                Buttons.Press((int)message.WParam);
                return true;
            case NcLeftUp when CaptionButtons.Has((int)message.WParam):
                if (Buttons.Release((int)message.WParam)) Run((int)message.WParam);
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
        var point = _window.PointToClient(onScreen);
        if (!IsMaximized && point.Y < _window.LogicalToDeviceUnits(StripHeight))
        {
            var corner = _window.LogicalToDeviceUnits(12);
            return point.X < corner ? HitTopLeft : point.X >= _window.ClientSize.Width - corner ? HitTopRight : HitTop;
        }
        if (Buttons.Bounds.Contains(point)) return Buttons.At(point.X - Buttons.Left);
        // Seen only while the interface does not cover the window yet.
        return point.Y < _window.LogicalToDeviceUnits(BarHeight) ? HitCaption : HitClient;
    }

    private void Run(int button)
    {
        switch (button)
        {
            case CaptionButtons.Minimize:
                _window.WindowState = FormWindowState.Minimized;
                break;
            case CaptionButtons.Maximize:
                _window.WindowState = IsMaximized ? FormWindowState.Normal : FormWindowState.Maximized;
                break;
            default:
                _window.Close();
                break;
        }
    }

    private void TrackLeave()
    {
        var request = new TrackRequest { Size = Marshal.SizeOf<TrackRequest>(), Flags = 0x2 | 0x10, Window = _window.Handle };
        TrackMouseEvent(ref request);
    }

    /// <remarks>Signed: a screen on the left of the main one has negative positions.</remarks>
    private static Point PointOf(nint value) => new((short)(value & 0xFFFF), (short)((value >> 16) & 0xFFFF));

    [StructLayout(LayoutKind.Sequential)]
    private struct TrackRequest
    {
        public int Size;
        public int Flags;
        public nint Window;
        public int HoverTime;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TrackMouseEvent(ref TrackRequest request);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsZoomed(nint window);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetricsForDpi(int index, int dpi);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
