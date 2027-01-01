using PrinterApp.App.Settings;
using PrinterApp.Bridge.Contract;
using PrinterApp.Storage.Files;
using PrinterApp.Updates;

namespace PrinterApp.App.Updates;

/// <summary>
/// Looks for a new version once a day at most, tells it once a day at most, and installs it only when asked to.
/// Nothing is downloaded before, and nothing is replaced while a page is on its way.
/// </summary>
public sealed class UpdateService : IDisposable
{
    private const int FormatVersion = 1;

    private static readonly TimeSpan FirstLook = TimeSpan.FromSeconds(10), LookAgain = TimeSpan.FromHours(1), Day = TimeSpan.FromDays(1);
    private static readonly TimeSpan BusyPause = TimeSpan.FromSeconds(1), ProgressPause = TimeSpan.FromMilliseconds(200);

    private readonly UpdateSetup _setup;
    private readonly string _version, _package;
    private readonly SettingsService _settings;
    private readonly Func<IDisposable?> _tryHold;
    private readonly Action<Exception> _report;
    private readonly TimeProvider _time;
    private readonly VersionedJsonFile<StoredUpdates> _file;
    private readonly UpdateClient? _client;
    private readonly ITimer? _timer;
    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _closing = new();
    private CancellationTokenSource? _cancel;
    private Task _working = Task.CompletedTask;

    private StoredUpdates _stored;
    private UpdateStage _stage = UpdateStage.Idle;
    private UpdateProblem? _problem;
    private UpdateCheckChoice _choice;
    private long _received;
    private bool _isAnnounced, _isJustInstalled, _hasStarted, _isClosing;

    /// <summary>Raised in order, from any thread.</summary>
    public event Action<UpdateState>? Changed;

    /// <summary>The new files are ready: the app has to close for them to take their place. Raised from any thread.</summary>
    public event Action? ReadyToInstall;

    /// <param name="tryHold">Keeps any work from starting, or answers null while some goes on. It is let go only if the app does not close.</param>
    public UpdateService(
        UpdateSetup setup, ProductInfo product, DataFolder folder, SettingsService settings, Func<IDisposable?> tryHold, Action<Exception> report, TimeProvider? time = null)
    {
        (_setup, _version, _settings, _tryHold, _report, _time) = (setup, product.Version, settings, tryHold, report, time ?? TimeProvider.System);
        _package = folder.PathOf("update.zip");
        _file = new(folder.PathOf("updates.json"), FormatVersion, report);
        _choice = settings.Current.UpdateChecks;
        _stored = StoredUpdates.None;
        if (setup.Source != UpdateSource.Releases) return;

        _stored = _file.Read() ?? StoredUpdates.None;
        TryDeletePackage();
        if (_stored.Installing is { } expected)
        {
            _isJustInstalled = expected == _version;
            if (!_isJustInstalled) _problem = UpdateProblem.InstallFailed;
            Store(_stored with { Installing = null });
        }
        if (_stored.Found is { } found && !ReleaseVersion.IsNewer(found.Version, _version)) Store(_stored with { Found = null });
        _stage = Rest;
        _client = new(UpdateSetup.FeedOf(product));
        settings.Changed += OnSettingsChanged;
        _timer = _time.CreateTimer(_ => Look(), null, FirstLook, LookAgain);
    }

    public UpdateState Current
    {
        get { lock (_gate) return State; }
    }

    /// <summary>To call once the interface shows: only then is the previous version not needed any more.</summary>
    internal void NoteStarted()
    {
        lock (_gate)
        {
            if (_hasStarted) return;
            _hasStarted = true;
            if (_setup.Source == UpdateSource.Releases && IsResting) Files.CleanUp();
        }
    }

    /// <summary>To call once the window closed. An installation that is not ready by then is given up.</summary>
    /// <returns>True when the app closed to be replaced.</returns>
    public bool Close()
    {
        lock (_gate)
        {
            _isClosing = true;
            return _stage == UpdateStage.Installing;
        }
    }

    // The mark of the copy that needs no installation would move the data of an installed one.
    private ProgramFiles Files => new(_setup.ProgramFolder, _setup.ProgramName, neverAdded: DataFolder.PortableMarker);

    private UpdateStage Rest => _stored.Found is null ? UpdateStage.Idle : UpdateStage.Available;

    private bool IsResting => _stage is UpdateStage.Idle or UpdateStage.Available;

    private UpdateState State => new(
        _setup.Source, _stage, _stored.LastCheck?.ToUnixTimeMilliseconds(),
        _stored.Found is { } found ? new(found.Version, found.Size, found.Notes.English, found.Notes.French) : null,
        _received, _problem, _isAnnounced && _choice == UpdateCheckChoice.Daily, _isJustInstalled);

    /// <summary>Asks now, because the user wants to know.</summary>
    public void Check() => StartCheck(isAsked: true);

    /// <summary>Hides the new version until the next day. The settings still show it.</summary>
    public void Postpone()
    {
        lock (_gate)
        {
            _isAnnounced = false;
            Store(_stored with { LastAnnounced = _time.GetUtcNow() });
            Tell();
        }
    }

    /// <summary>Downloads the new version, then closes the app to install it once nothing prints or scans.</summary>
    public void Install()
    {
        lock (_gate)
        {
            if (_stage != UpdateStage.Available || _stored.Found is not { } release || _closing.IsCancellationRequested) return;
            var cancel = _cancel = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
            (_stage, _received, _problem, _isJustInstalled) = (UpdateStage.Downloading, 0, null, false);
            Tell();
            _working = Task.Run(() => InstallAsync(release, cancel));
        }
    }

    /// <summary>Gives up the installation while it still can be.</summary>
    public void Cancel()
    {
        lock (_gate)
        {
            if (_stage is UpdateStage.Downloading or UpdateStage.Waiting) _cancel?.Cancel();
        }
    }

    /// <summary>The user read how it ended.</summary>
    public void Dismiss()
    {
        lock (_gate)
        {
            // Neither is the new version announced again right behind.
            (_problem, _isJustInstalled, _isAnnounced) = (null, false, false);
            Tell();
        }
    }

    /// <summary>What the clock asks for, unless the user does not want it.</summary>
    internal void Look()
    {
        lock (_gate)
        {
            if (_choice != UpdateCheckChoice.Daily) return;
            AnnounceWhenDue();
        }
        StartCheck(isAsked: false);
    }

    private void StartCheck(bool isAsked)
    {
        lock (_gate)
        {
            if (_client is null || !IsResting || _closing.IsCancellationRequested) return;
            if (!isAsked && !IsDue(_stored.LastRequest)) return;
            Store(_stored with { LastRequest = _time.GetUtcNow() });
            _stage = UpdateStage.Checking;
            if (isAsked) _problem = null;
            Tell();
            _working = Task.Run(() => CheckAsync(_client, isAsked));
        }
    }

    private async Task CheckAsync(UpdateClient client, bool isAsked)
    {
        try
        {
            var latest = await client.ReadLatestAsync(_closing.Token);
            lock (_gate)
            {
                Store(_stored with
                {
                    LastCheck = _time.GetUtcNow(),
                    Found = latest is not null && ReleaseVersion.IsNewer(latest.Version, _version) ? latest : null,
                });
                _stage = Rest;
                if (!isAsked) AnnounceWhenDue();
                Tell();
            }
        }
        catch (Exception ex)
        {
            if (!_closing.IsCancellationRequested) _report(ex);
            lock (_gate)
            {
                _stage = Rest;
                // Nobody asked for it: being offline is not a problem to tell.
                if (isAsked) _problem = UpdateProblem.CheckFailed;
                Tell();
            }
        }
    }

    private async Task InstallAsync(Release release, CancellationTokenSource cancel)
    {
        UpdateProblem? problem = null;
        IDisposable? hold = null;
        try
        {
            await _client!.DownloadAsync(release, _package, Received(), cancel.Token);
            Files.Prepare(_package);
            TryDeletePackage();
            hold = await WaitForQuietAsync(cancel.Token);
            lock (_gate)
            {
                if (_isClosing) cancel.Cancel();
                cancel.Token.ThrowIfCancellationRequested();
                Store(_stored with { Installing = release.Version });
                _stage = UpdateStage.Installing;
                Tell();
            }
            ReadyToInstall?.Invoke();
            return;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            // Nothing to tell: the user asked for it, or the app closes.
        }
        catch (Exception ex)
        {
            _report(ex);
            problem = ex switch
            {
                UntrustedPackageException => UpdateProblem.Untrusted,
                HttpRequestException or OperationCanceledException => UpdateProblem.DownloadFailed,
                _ => UpdateProblem.InstallFailed,
            };
        }
        finally
        {
            // First forgotten: a click must not reach it once it is disposed.
            lock (_gate) _cancel = null;
            cancel.Dispose();
        }
        hold?.Dispose();
        Files.Discard();
        TryDeletePackage();
        lock (_gate)
        {
            (_stage, _problem) = (Rest, problem);
            Tell();
        }
    }

    private async Task<IDisposable> WaitForQuietAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _stage = UpdateStage.Waiting;
            Tell();
        }
        while (true)
        {
            if (_tryHold() is { } hold) return hold;
            await Task.Delay(BusyPause, _time, cancellationToken);
        }
    }

    private Action<long> Received()
    {
        var last = _time.GetTimestamp();
        return received =>
        {
            lock (_gate)
            {
                _received = received;
                if (_time.GetElapsedTime(last) < ProgressPause) return;
                last = _time.GetTimestamp();
                Tell();
            }
        };
    }

    private void AnnounceWhenDue()
    {
        if (_stored.Found is null || _isAnnounced || !IsResting || !IsDue(_stored.LastAnnounced)) return;
        _isAnnounced = true;
        Store(_stored with { LastAnnounced = _time.GetUtcNow() });
        Tell();
    }

    private void OnSettingsChanged(AppSettings settings)
    {
        lock (_gate)
        {
            if (settings.UpdateChecks == _choice) return;
            _choice = settings.UpdateChecks;
            Tell();
        }
        Look();
    }

    /// <summary>A clock that was set back must not stop the checks for years.</summary>
    private bool IsDue(DateTimeOffset? last) => last is not { } moment || _time.GetUtcNow() - moment is var age && (age >= Day || age < TimeSpan.Zero);

    private void Tell() => Changed?.Invoke(State);

    private void Store(StoredUpdates stored)
    {
        _stored = stored;
        try
        {
            _file.Write(stored);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _report(ex);
        }
    }

    private void TryDeletePackage()
    {
        try
        {
            File.Delete(_package);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _report(ex);
        }
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _timer?.Dispose();
        _closing.Cancel();
        try
        {
            _working.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException ex)
        {
            _report(ex);
        }
        _client?.Dispose();
    }
}
