namespace PrinterApp.WindowsShell.Window;

/// <summary>Knows whether a dialog of Windows is on the screen, even when its answer is no longer waited for.</summary>
internal sealed class AskedDialog
{
    private volatile bool _isOpen;

    /// <summary>Can be read from any thread.</summary>
    public bool IsOpen => _isOpen;

    public DialogResult Show(CommonDialog dialog, Form owner)
    {
        _isOpen = true;
        try
        {
            return dialog.ShowDialog(owner);
        }
        finally
        {
            _isOpen = false;
        }
    }
}
