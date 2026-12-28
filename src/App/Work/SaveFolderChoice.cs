using PrinterApp.Storage.Files;

namespace PrinterApp.App.Work;

/// <summary>The folder that scans are saved in, kept from one start to the next.</summary>
internal sealed class SaveFolderChoice
{
    private const int FormatVersion = 1;

    private readonly VersionedJsonFile<Choice> _file;
    private readonly ISystemFolders _system;
    private readonly Action<Exception> _report;
    private volatile string? _chosen;

    public SaveFolderChoice(DataFolder folder, ISystemFolders system, Action<Exception> report)
    {
        (_system, _report) = (system, report);
        _file = new(folder.PathOf("save-folder.json"), FormatVersion, report);
        _chosen = _file.Read()?.Folder;
    }

    /// <summary>It may be gone: a drive can be unplugged.</summary>
    public string Path => _chosen ?? _system.Documents;

    /// <summary>What to call it. The interface never sees the whole path.</summary>
    public string Name => System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(Path)) is { Length: > 0 } name ? name : Path;

    public async Task ChooseAsync(CancellationToken cancellationToken)
    {
        if (await _system.PickAsync(Path, cancellationToken) is not { } folder) return;
        _chosen = folder;
        try
        {
            _file.Write(new(folder));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // It holds until the app stops, which is what matters now.
            _report(ex);
        }
    }

    internal sealed record Choice(string? Folder);
}
