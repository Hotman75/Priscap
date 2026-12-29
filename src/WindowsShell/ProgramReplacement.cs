using System.ComponentModel;
using System.Diagnostics;
using PrinterApp.App;
using PrinterApp.Bridge.Contract;
using PrinterApp.Updates;

namespace PrinterApp.WindowsShell;

/// <summary>
/// The very end of the program when a new version is ready. Everything it needs is loaded before:
/// a program made of one file may read itself again, and that file is about to change.
/// </summary>
internal sealed class ProgramReplacement(string folder, string[] arguments, LanguageChoice language)
{
    private readonly ProgramFiles _files = new(folder);
    private readonly ProcessStartInfo _again = new(Environment.ProcessPath!, arguments) { UseShellExecute = false };

    private readonly string _name = ProductInfo.Current.Name;
    private readonly string _notReopened = ShellText.Get("shell.notReopened", language);

    /// <summary>Starts the new version, or the current one again when it could not be replaced: it tells so itself.</summary>
    public void Run()
    {
        var isReplaced = _files.TryApply();
        try
        {
            Process.Start(_again)?.Dispose();
        }
        catch (Win32Exception) when (!isReplaced)
        {
            TellNotReopened();
        }
        catch (Win32Exception)
        {
            // Refused by Windows or an antivirus: better the previous version than none.
            _files.PutBack();
            try
            {
                Process.Start(_again)?.Dispose();
            }
            catch (Win32Exception)
            {
                TellNotReopened();
            }
        }
    }

    private void TellNotReopened() =>
        MessageBox.Show(_notReopened, _name, MessageBoxButtons.OK, MessageBoxIcon.Error);
}
