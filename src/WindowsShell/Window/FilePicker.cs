using PrinterApp.App.Documents;
using PrinterApp.Bridge.Contract;
using PrinterApp.WindowsShell.Web;

namespace PrinterApp.WindowsShell.Window;

/// <summary>The "Open" dialog of Windows.</summary>
internal sealed class FilePicker : IFilePicker
{
    private const string Known = "*.pdf;*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.gif;*.tif;*.tiff;*.heic;*.heif;*.avif";

    private readonly AskedDialog _dialog = new();
    private Form? _owner;
    private Func<LanguageChoice> _language = () => LanguageChoice.System;

    public bool IsAsking => _dialog.IsOpen;

    /// <summary>The window exists after the services that need the dialog.</summary>
    public void Attach(Form owner, Func<LanguageChoice> language) => (_owner, _language) = (owner, language);

    public Task<string?> PickAsync(CancellationToken cancellationToken)
    {
        var owner = _owner ?? throw new InvalidOperationException("The window is not there yet.");
        return owner.AskAsync(() => Ask(owner), cancellationToken);
    }

    private string? Ask(Form owner)
    {
        var language = _language();
        using var dialog = new OpenFileDialog
        {
            Title = ShellText.Get("shell.chooseFile", language),
            Filter = $"{ShellText.Get("shell.knownFiles", language)}|{Known}|{ShellText.Get("shell.allFiles", language)}|*.*",
        };
        return _dialog.Show(dialog, owner) == DialogResult.OK ? dialog.FileName : null;
    }
}
