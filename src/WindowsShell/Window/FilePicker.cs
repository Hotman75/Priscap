using PrinterApp.App.Documents;
using PrinterApp.Bridge.Contract;
using PrinterApp.WindowsShell.Web;

namespace PrinterApp.WindowsShell.Window;

/// <summary>The "Open" dialog of Windows.</summary>
internal sealed class FilePicker : IFilePicker
{
    private const string Known = "*.pdf;*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.gif";

    private Form? _owner;
    private Func<LanguageChoice> _language = () => LanguageChoice.System;

    /// <summary>The window exists after the services that need the dialog.</summary>
    public void Attach(Form owner, Func<LanguageChoice> language) => (_owner, _language) = (owner, language);

    public Task<string?> PickAsync(CancellationToken cancellationToken)
    {
        var owner = _owner ?? throw new InvalidOperationException("The window is not there yet.");
        var answer = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        owner.Post(() =>
        {
            try
            {
                answer.SetResult(cancellationToken.IsCancellationRequested ? null : Ask(owner));
            }
            catch (Exception ex)
            {
                answer.SetException(ex);
            }
        });
        // Windows offers no safe way to close the dialog: the answer is just no longer waited for.
        return answer.Task.WaitAsync(cancellationToken);
    }

    private string? Ask(Form owner)
    {
        var language = _language();
        using var dialog = new OpenFileDialog
        {
            Title = ShellText.Get("shell.chooseFile", language),
            Filter = $"{ShellText.Get("shell.knownFiles", language)}|{Known}|{ShellText.Get("shell.allFiles", language)}|*.*",
        };
        return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileName : null;
    }
}
