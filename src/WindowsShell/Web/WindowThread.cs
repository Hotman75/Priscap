namespace PrinterApp.WindowsShell.Web;

/// <summary>The web view only accepts calls from the thread that created it.</summary>
internal static class WindowThread
{
    /// <summary>Runs the action on the thread of the window, or not at all once it is closed.</summary>
    public static void Post(this Control control, Action action)
    {
        try
        {
            control.BeginInvoke(() =>
            {
                if (!control.IsDisposed) action();
            });
        }
        catch (InvalidOperationException) when (control.IsDisposed || !control.IsHandleCreated)
        {
            // The window closed while a command was finishing: nobody is left to answer.
        }
    }
}
