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

    /// <summary>Shows a dialog on the thread of the window and waits for its answer.</summary>
    public static Task<string?> AskAsync(this Control control, Func<string?> ask, CancellationToken cancellationToken)
    {
        var answer = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        control.Post(() =>
        {
            try
            {
                answer.SetResult(cancellationToken.IsCancellationRequested ? null : ask());
            }
            catch (Exception ex)
            {
                answer.SetException(ex);
            }
        });
        // Windows offers no safe way to close the dialog: the answer is just no longer waited for.
        return answer.Task.WaitAsync(cancellationToken);
    }
}
