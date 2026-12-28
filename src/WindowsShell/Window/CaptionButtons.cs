namespace PrinterApp.WindowsShell.Window;

/// <summary>Minimize, maximize and close, over the bar of the interface; they keep working when the interface does not.</summary>
internal sealed class CaptionButtons : Control
{
    /// <summary>Same width in top-bar.css.</summary>
    public const int LogicalWidth = 138;

    private static readonly CaptionPlace[] Order = [CaptionPlace.Minimize, CaptionPlace.Maximize, CaptionPlace.Close];

    /// <param name="text">Gives a sentence of the interface in the language of the moment.</param>
    public CaptionButtons(Func<string, string> text)
    {
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        foreach (var place in Order)
        {
            var button = new CaptionButton(place, text);
            button.Click += (_, _) => Used?.Invoke(place);
            Controls.Add(button);
        }
    }

    public event Action<CaptionPlace>? Used;

    /// <summary>After a change of size, of state or of focus of the window.</summary>
    public void Redraw() => Invalidate(invalidateChildren: true);

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        for (var i = 0; i < Controls.Count; i++)
        {
            var left = i * Width / Controls.Count;
            Controls[i].Bounds = new Rectangle(left, 0, ((i + 1) * Width / Controls.Count) - left, Height);
        }
    }
}
