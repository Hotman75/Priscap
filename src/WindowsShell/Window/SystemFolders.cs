using System.Diagnostics;
using PrinterApp.App.Work;
using PrinterApp.Bridge.Contract;
using PrinterApp.WindowsShell.Web;

namespace PrinterApp.WindowsShell.Window;

/// <summary>The folders of the user, in the dialogs and the explorer of Windows.</summary>
internal sealed class SystemFolders : ISystemFolders
{
    private readonly AskedDialog _dialog = new();
    private Form? _owner;
    private Func<LanguageChoice> _language = () => LanguageChoice.System;

    public bool IsAsking => _dialog.IsOpen;

    /// <summary>The window exists after the services that need the dialog.</summary>
    public void Attach(Form owner, Func<LanguageChoice> language) => (_owner, _language) = (owner, language);

    public string Documents => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    public Task<string?> PickAsync(string current, CancellationToken cancellationToken)
    {
        var owner = _owner ?? throw new InvalidOperationException("The window is not there yet.");
        return owner.AskAsync(() =>
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = ShellText.Get("shell.chooseFolder", _language()),
                UseDescriptionForTitle = true,
                SelectedPath = current,
            };
            return _dialog.Show(dialog, owner) == DialogResult.OK ? dialog.SelectedPath : null;
        }, cancellationToken);
    }

    public void Show(string file)
    {
        // The explorer wants the quotes around the path only. A path of Windows never holds one.
        var explorer = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"/select,\"{file}\"");
        using var _ = Process.Start(explorer);
    }
}
