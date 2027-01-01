using PrinterApp.App;
using PrinterApp.App.Hosting;
using PrinterApp.App.Phone;
using PrinterApp.App.Printers;
using PrinterApp.App.Updates;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Phone;
using PrinterApp.Storage.Files;
using PrinterApp.Storage.Journal;
using PrinterApp.Updates;
using PrinterApp.WindowsOcr;
using PrinterApp.WindowsPlatform.Network;
using PrinterApp.WindowsPlatform.Packaging;
using PrinterApp.WindowsPlatform.Printing;
using PrinterApp.WindowsShell.DevicePages;
using PrinterApp.WindowsShell.Photos;
using PrinterApp.WindowsShell.Web;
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
            // Once everything is closed: the new version needs the data folder for itself.
            Run(arguments)?.Run();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nowhere to write, not even the log.
            MessageBox.Show(ShellText.Get("shell.folderUnavailable", LanguageChoice.System), ProductInfo.Current.Name,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <returns>What remains to do when the app closed to install a new version.</returns>
    private static ProgramReplacement? Run(string[] arguments)
    {
        // Before the data folder is looked for: the file that tells where it is may be the one to put back.
        new ProgramFiles(AppContext.BaseDirectory).Repair();
        var folder = DataFolder.Locate(
            ShellOptions.Parse(arguments).DataFolder,
            AppContext.BaseDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            ProductInfo.Current.FileName);

        using var instance = new SingleInstance(folder.Root);
        if (!instance.IsFirst)
        {
            instance.ShowFirst();
            return null;
        }

        var product = ProductInfo.Current;
        var isInstalled = InstalledCopy.IsIn(AppContext.BaseDirectory);
        // The installer looks for it, so as not to replace or remove a program that runs.
        using var running = isInstalled ? new Mutex(false, $"{product.FileName}.installed") : null;
        if (isInstalled) InstalledApps.NoteVersion(product.FileName, AppContext.BaseDirectory, product.Version);

        var journal = new LocalJournal(folder.PathOf("logs"));
        journal.Privacy.Hide(Environment.UserName, "user");
        journal.Privacy.Hide(Environment.MachineName, "computer");
        Application.ThreadException += (_, e) => journal.Failure(e.Exception);

        var files = new FilePicker();
        var folders = new SystemFolders();
        using var devicePages = new DevicePageView(folder.PathOf("device-page"), journal.Failure);
        var updates = UpdateSetup.For(AppContext.BaseDirectory, StorePackage.IsCurrent, ProductInfo.Current) with
        {
            ProgramName = Path.GetFileName(Environment.ProcessPath),
        };
        using var host = new AppHost(folder, journal, new ContentItem("image/svg+xml", () => Resources.Open("app.svg")!),
            DeviceNetwork.Local(new ArpMacAddressReader(), InstalledPrinterHosts.Read), new WindowsPrintQueues(), files, folders, new SystemBrowser(), new WindowsTextRecognizer(), updates, PhoneExchange(), devicePages);
        using var window = new MainWindow(host, folder);
        files.Attach(window, () => host.Settings.Current.Language);
        folders.Attach(window, () => host.Settings.Current.Language);
        devicePages.Attach(window, window.Interface);
        instance.WhenAsked(window.ComeForward);
        host.Updates.ReadyToInstall += window.CloseSoon;
        Application.Run(window);
        return host.Updates.Close() ? new ProgramReplacement(updates.ProgramFolder, arguments, host.Settings.Current.Language) : null;
    }

    private static PhoneSetup PhoneExchange() => new(
        ProductInfo.Current.FileName.ToLowerInvariant(),
        new WindowsNetworks(),
        new WindowsPictureConverter(),
        path => Resources.Open("ui/phone/" + path) is { } part ? new PhoneFile(part, MediaTypes.Of(path)) : null,
        NetworkSettings.Open);
}
