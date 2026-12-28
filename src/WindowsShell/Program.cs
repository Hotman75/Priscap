using PrinterApp.App;
using PrinterApp.App.Hosting;
using PrinterApp.App.Printers;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Storage.Files;
using PrinterApp.Storage.Journal;
using PrinterApp.WindowsPlatform.Network;
using PrinterApp.WindowsPlatform.Printing;
using PrinterApp.WindowsShell.Window;

namespace PrinterApp.WindowsShell;

internal static class Program
{
    [STAThread]
    private static void Main(string[] arguments)
    {
        ApplicationConfiguration.Initialize();
        // The frame of the window is black in both themes, like the bar below it.
        Application.SetColorMode(SystemColorMode.Dark);

        try
        {
            Run(arguments);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nowhere to write, not even the log.
            MessageBox.Show(ShellText.Get("shell.folderUnavailable", LanguageChoice.System), ProductInfo.Current.Name,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void Run(string[] arguments)
    {
        var folder = DataFolder.Locate(
            ShellOptions.Parse(arguments).DataFolder,
            AppContext.BaseDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            ProductInfo.Current.FileName);

        using var instance = new SingleInstance(folder.Root);
        if (!instance.IsFirst)
        {
            instance.ShowFirst();
            return;
        }

        var journal = new LocalJournal(folder.PathOf("logs"));
        journal.Privacy.Hide(Environment.UserName, "user");
        journal.Privacy.Hide(Environment.MachineName, "computer");
        Application.ThreadException += (_, e) => journal.Failure(e.Exception);

        var files = new FilePicker();
        var folders = new SystemFolders();
        using var host = new AppHost(folder, journal, new ContentItem("image/svg+xml", () => Resources.Open("app.svg")!),
            DeviceNetwork.Local(new ArpMacAddressReader(), InstalledPrinterHosts.Read), files, folders);
        using var window = new MainWindow(host, folder);
        files.Attach(window, () => host.Settings.Current.Language);
        folders.Attach(window, () => host.Settings.Current.Language);
        instance.WhenAsked(window.ComeForward);
        Application.Run(window);
    }
}
