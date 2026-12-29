namespace PrinterApp.App.Documents;

/// <summary>The dialog of the system that chooses a file.</summary>
public interface IFilePicker
{
    /// <summary>True while the dialog is on the screen, even when its answer is no longer waited for. Can be read from any thread.</summary>
    bool IsAsking { get; }

    /// <returns>The path of the file, or null when the user gave up.</returns>
    Task<string?> PickAsync(CancellationToken cancellationToken);
}
