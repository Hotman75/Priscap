namespace PrinterApp.App.Documents;

/// <summary>The dialog of the system that chooses a file.</summary>
public interface IFilePicker
{
    /// <returns>The path of the file, or null when the user gave up.</returns>
    Task<string?> PickAsync(CancellationToken cancellationToken);
}
