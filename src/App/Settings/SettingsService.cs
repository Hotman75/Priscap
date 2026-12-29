using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Settings;

/// <summary>The choices of the user, kept from one session to the next.</summary>
public sealed class SettingsService
{
    private const int FormatVersion = 1;

    private readonly VersionedJsonFile<AppSettings> _file;
    private readonly Lock _gate = new();

    public AppSettings Current { get; private set; }

    public event Action<AppSettings>? Changed;

    public SettingsService(DataFolder folder, Action<Exception> report)
    {
        _file = new(folder.PathOf("settings.json"), FormatVersion, report);
        Current = _file.Read() ?? AppSettings.Default;
    }

    public AppSettings Save(AppSettings settings)
    {
        lock (_gate)
        {
            if (settings == Current) return Current;
            try
            {
                if (_file.IsUnread) settings = OnTopOfStored(settings);
                _file.Write(settings);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new BridgeException(BridgeErrorCodes.StorageFailed, inner: ex);
            }
            Current = settings;
            // Announced before the next change can start, so that listeners always end on the last one.
            Changed?.Invoke(settings);
            return settings;
        }
    }

    /// <summary>The file was locked at the start: only what the user just changed may replace what it holds.</summary>
    private AppSettings OnTopOfStored(AppSettings chosen)
    {
        var stored = _file.Read();
        if (_file.IsUnread) throw new IOException("The stored settings cannot be read.");
        if (stored is null) return chosen;
        return new(
            chosen.Theme == Current.Theme ? stored.Theme : chosen.Theme,
            chosen.Language == Current.Language ? stored.Language : chosen.Language,
            chosen.InkSaving == Current.InkSaving ? stored.InkSaving : chosen.InkSaving,
            chosen.UpdateChecks == Current.UpdateChecks ? stored.UpdateChecks : chosen.UpdateChecks);
    }
}
