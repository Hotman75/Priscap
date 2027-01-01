using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace PrinterApp.WindowsShell.Window;

/// <summary>
/// One button of the window. It tells Windows which one it is, so that Windows offers its snap layouts; the mouse then
/// speaks to it as to the frame of a window.
/// </summary>
/// <remarks>
/// It must answer the mouse itself: a place declared transparent falls to the web view behind, not to the window.
/// </remarks>
internal sealed partial class CaptionButton : Button
{
    private const int NcHitTest = 0x84;
    private const int NcMouseMove = 0xA0;
    private const int NcLeftDown = 0xA1;
    private const int NcLeftUp = 0xA2;
    private const int NcLeftDoubleClick = 0xA3;
    private const int NcMouseLeave = 0x2A2;

    private static readonly Color CloseHover = Color.FromArgb(0xC4, 0x2B, 0x1C);

    private readonly CaptionPlace _place;
    private readonly Func<string, string> _text;
    private readonly CaptionButtons _group;
    private bool _isHovered;
    private bool _isPressed;

    public CaptionButton(CaptionPlace place, Func<string, string> text, CaptionButtons group)
    {
        _place = place;
        _text = text;
        _group = group;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        // In dark mode, Windows itself paints a button of the standard style, over what is drawn here.
        FlatStyle = FlatStyle.Flat;
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
    }

    private bool IsWindowMaximized => FindForm()?.WindowState == FormWindowState.Maximized;

    private string NameNow => _text(_place switch
    {
        CaptionPlace.Minimize => "shell.minimize",
        CaptionPlace.Maximize => IsWindowMaximized ? "shell.restore" : "shell.maximize",
        _ => "shell.close",
    });

    protected override AccessibleObject CreateAccessibilityInstance() => new Access(this);

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case NcHitTest:
                m.Result = _group.EdgeAt(ScreenPoint.Of(m.LParam)) ?? (int)_place;
                return;
            case NcMouseMove when m.WParam != (int)_place:
                Show(isHovered: false, _isPressed && MouseButtons.HasFlag(MouseButtons.Left));
                break;
            case NcLeftDown or NcLeftDoubleClick when m.WParam != (int)_place:
                // The edge of the window, not the button: the window resizes itself.
                Show(isHovered: false, isPressed: false);
                if (FindForm() is { } window) SendMessage(window.Handle, m.Msg, m.WParam, m.LParam);
                return;
            case NcMouseMove:
                // Released elsewhere, it is no longer held.
                Show(isHovered: true, _isPressed && MouseButtons.HasFlag(MouseButtons.Left));
                TrackLeave();
                break;
            case NcMouseLeave:
                // Still held, it is pressed again if the mouse comes back.
                Show(isHovered: false, _isPressed);
                break;
            case NcLeftDown or NcLeftDoubleClick:
                // The usual answer would draw the buttons of an older Windows.
                Show(_isHovered, isPressed: true);
                return;
            case NcLeftUp:
                var isClick = _isPressed && m.WParam == (int)_place;
                Show(_isHovered, isPressed: false);
                if (isClick) OnClick(EventArgs.Empty);
                return;
        }
        base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var contrast = SystemInformation.HighContrast;
        var isActive = Form.ActiveForm == FindForm();
        var back = _isHovered ? (contrast ? SystemColors.Highlight : Lit()) : contrast ? SystemColors.Window : WindowColors.Shell;
        var sign = contrast ? (_isHovered ? SystemColors.HighlightText : SystemColors.WindowText)
            : _isHovered || isActive ? Color.White : Color.FromArgb(0x9A, 0x9D, 0xA3);
        pevent.Graphics.Clear(back);
        DrawSign(pevent.Graphics, sign);
    }

    private void Show(bool isHovered, bool isPressed)
    {
        if (isHovered == _isHovered && isPressed == _isPressed) return;
        (_isHovered, _isPressed) = (isHovered, isPressed);
        Invalidate();
    }

    private Color Lit()
    {
        var color = _place == CaptionPlace.Close ? CloseHover : WindowColors.ShellHover;
        return _isPressed ? ControlPaint.Dark(color, 0.1f) : color;
    }

    private void DrawSign(Graphics graphics, Color color)
    {
        var size = LogicalToDeviceUnits(10);
        var x = (Width - size) / 2;
        var y = _group.Strip + ((Height - _group.Strip - size) / 2);
        using var pen = new Pen(color, Math.Max(1, DeviceDpi / 96));
        switch (_place)
        {
            case CaptionPlace.Minimize:
                graphics.DrawLine(pen, x, y + (size / 2), x + size, y + (size / 2));
                break;
            case CaptionPlace.Maximize when IsWindowMaximized:
                var step = LogicalToDeviceUnits(2);
                graphics.DrawRectangle(pen, x, y + step, size - step, size - step);
                graphics.DrawLines(pen, [new Point(x + step, y + step), new Point(x + step, y), new Point(x + size, y), new Point(x + size, y + size - step), new Point(x + size - step, y + size - step)]);
                break;
            case CaptionPlace.Maximize:
                graphics.DrawRectangle(pen, x, y, size, size);
                break;
            default:
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.DrawLine(pen, x, y, x + size, y + size);
                graphics.DrawLine(pen, x + size, y, x, y + size);
                break;
        }
    }

    private void TrackLeave()
    {
        var request = new TrackRequest { Size = Marshal.SizeOf<TrackRequest>(), Flags = 0x2 | 0x10, Window = Handle };
        TrackMouseEvent(ref request);
    }

    /// <summary>The name follows the language and the state of the window.</summary>
    private sealed class Access(CaptionButton owner) : ButtonBaseAccessibleObject(owner)
    {
        public override string? Name => owner.NameNow;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrackRequest
    {
        public int Size;
        public int Flags;
        public nint Window;
        public int HoverTime;
    }

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint window, int message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TrackMouseEvent(ref TrackRequest request);
}
