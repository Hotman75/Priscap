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
}
