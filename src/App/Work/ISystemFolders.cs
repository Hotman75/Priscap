namespace PrinterApp.App.Work;

/// <summary>What the app asks of the system about folders.</summary>
public interface ISystemFolders
{
    /// <summary>Where the user usually keeps documents.</summary>
    string Documents { get; }

    /// <summary>True while the dialog is on the screen, even when its answer is no longer waited for. Can be read from any thread.</summary>
    bool IsAsking { get; }

    /// <summary>Asks the user for a folder.</summary>
    /// <param name="current">Shown first.</param>
    /// <returns>Null when the user gives up.</returns>
    Task<string?> PickAsync(string current, CancellationToken cancellationToken);

    /// <summary>Shows a file in its folder.</summary>
    void Show(string file);
}
