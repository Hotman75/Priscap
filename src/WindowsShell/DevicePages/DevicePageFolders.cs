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

    /// <summary>The browser lets go of its files a little after it said it was gone, and may write one more on its way out.</summary>
    public static async Task DeleteSoonAsync(string folder)
    {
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
