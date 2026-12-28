using System.Drawing.Drawing2D;

namespace PrinterApp.WindowsShell.Window;

/// <summary>
/// Minimize, maximize and close, drawn over the bar of the interface. The window answers for them, so that Windows offers
/// its snap layouts; they keep working when the interface does not.
/// </summary>
internal sealed class CaptionButtons : Control
{
    /// <summary>Same width in top-bar.css.</summary>
    public const int LogicalWidth = 138;

    // The numbers Windows gives to these places of a window.
    public const int Minimize = 8;
    public const int Maximize = 9;
    public const int CloseButton = 20;

    private const int NcHitTest = 0x84;
    private const int HitTransparent = -1;

    private static readonly int[] Order = [Minimize, Maximize, CloseButton];
    private static readonly Color CloseHover = Color.FromArgb(0xC4, 0x2B, 0x1C);

    private int _hovered;
    private int _pressed;

    public CaptionButtons()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
    }

    public static bool Has(int place) => Array.IndexOf(Order, place) >= 0;

    /// <summary>The button under a position counted from the left of this control.</summary>
    public int At(int x) => Order[Math.Clamp(x * Order.Length / Math.Max(1, Width), 0, Order.Length - 1)];

    public void Hover(int place)
    {
        var hovered = Has(place) ? place : 0;
        if (hovered == _hovered) return;
        _hovered = hovered;
        if (hovered != _pressed) _pressed = 0;
        Invalidate();
    }

    public void Press(int place)
    {
        _pressed = place;
        Invalidate();
    }

    /// <summary>True when the button was also pressed here.</summary>
    public bool Release(int place)
    {
        var isClick = _pressed == place;
        _pressed = 0;
        Invalidate();
        return isClick;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NcHitTest) m.Result = HitTransparent;
        else base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var contrast = SystemInformation.HighContrast;
        var graphics = e.Graphics;
        graphics.Clear(contrast ? SystemColors.Window : WindowColors.Shell);
        for (var i = 0; i < Order.Length; i++)
        {
            var place = Order[i];
            var left = i * Width / Order.Length;
            var area = new Rectangle(left, 0, ((i + 1) * Width / Order.Length) - left, Height);
            var isLit = place == _hovered;
            if (isLit)
            {
                using var fill = new SolidBrush(contrast ? SystemColors.Highlight : Lit(place));
                graphics.FillRectangle(fill, area);
            }
            var isActive = Form.ActiveForm == FindForm();
            var color = contrast ? (isLit ? SystemColors.HighlightText : SystemColors.WindowText)
                : isLit || isActive ? Color.White : Color.FromArgb(0x9A, 0x9D, 0xA3);
            DrawSign(graphics, place, area, color);
        }
    }

    private Color Lit(int place)
    {
        var color = place == CloseButton ? CloseHover : WindowColors.ShellHover;
        return place == _pressed ? ControlPaint.Dark(color, 0.1f) : color;
    }

    private void DrawSign(Graphics graphics, int place, Rectangle area, Color color)
    {
        var size = LogicalToDeviceUnits(10);
        var x = area.X + ((area.Width - size) / 2);
        var y = area.Y + ((area.Height - size) / 2);
        using var pen = new Pen(color, Math.Max(1, DeviceDpi / 96));
        switch (place)
        {
            case Minimize:
                graphics.DrawLine(pen, x, y + (size / 2), x + size, y + (size / 2));
                break;
            case Maximize when FindForm()?.WindowState == FormWindowState.Maximized:
                var step = LogicalToDeviceUnits(2);
                graphics.DrawRectangle(pen, x, y + step, size - step, size - step);
                graphics.DrawLines(pen, [new Point(x + step, y + step), new Point(x + step, y), new Point(x + size, y), new Point(x + size, y + size - step), new Point(x + size - step, y + size - step)]);
                break;
            case Maximize:
                graphics.DrawRectangle(pen, x, y, size, size);
                break;
            default:
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.DrawLine(pen, x, y, x + size, y + size);
                graphics.DrawLine(pen, x + size, y, x, y + size);
                graphics.SmoothingMode = SmoothingMode.None;
                break;
        }
    }
}
