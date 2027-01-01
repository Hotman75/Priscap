using System.ComponentModel;
using System.Diagnostics;

namespace PrinterApp.WindowsShell.DevicePages;

/// <summary>A new folder for each page shown, so that nothing of one is found by the next.</summary>
internal sealed class DevicePageFolders(string root)
{
    public string Create() => Directory.CreateDirectory(Path.Combine(root, Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>What the browser still holds goes at the next start.</summary>
    public void DeleteAll()
    {
        try
        {
            foreach (var folder in Directory.Exists(root) ? Directory.GetDirectories(root) : []) Delete(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Another time.
        }
    }

    /// <summary>The browser lets go of its files a little after its end, and the processes it started may write one more on their way out.</summary>
    /// <param name="browser">Null when there is none to wait for.</param>
    public static async Task DeleteAfterAsync(Process? browser, string folder)
    {
        using (browser)
        {
            try
            {
                if (browser is not null) await browser.WaitForExitAsync();
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                // It cannot be watched: the attempts below are all there is.
            }
        }
        for (var attempt = 0; attempt < 40; attempt++)
        {
            await Task.Run(() => Delete(folder));
            await Task.Delay(250);
            if (!Directory.Exists(folder)) return;
        }
    }

    private static void Delete(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Another time.
        }
    }
}
