using System.Collections.Concurrent;
using PrinterApp.App.Settings;
using PrinterApp.App.Tests.Tools;
using PrinterApp.App.Updates;
using PrinterApp.Bridge.Contract;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;
using PrinterApp.Updates.Tests.Tools;

namespace PrinterApp.App.Tests;

public sealed class UpdateServiceTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly ReleaseServer _server = new();
    private readonly SetClock _clock = new();
    private readonly DataFolder _data;
    private readonly string _program;
    private readonly SettingsService _settings;
    private readonly List<UpdateService> _opened = [];
    private volatile bool _isBusy;
    private int _held;

    private sealed class Held : IDisposable
    {
        private readonly UpdateServiceTests _tests;

        public Held(UpdateServiceTests tests) => Interlocked.Increment(ref (_tests = tests)._held);

        public void Dispose() => Interlocked.Decrement(ref _tests._held);
    }

    public UpdateServiceTests()
    {
        _data = DataFolder.Locate(Path.Combine(_folder.Root, "data"), _folder.Root, _folder.Root, "Sample");
        _program = Directory.CreateDirectory(Path.Combine(_folder.Root, "program")).FullName;
        File.WriteAllText(Path.Combine(_program, "Sample.exe"), "old program");
        _settings = new(_data, _ => { });
    }

    private UpdateService Open(string version = "0.1.0", UpdateSource source = UpdateSource.Releases)
    {
        var product = new ProductInfo("Sample", ReleaseServer.Product, version, "", _server.Latest.ToString(), _server.PublicKey);
        var service = new UpdateService(new(source, _program), product, _data, _settings, () => _isBusy ? null : new Held(this), _ => { }, _clock);
        _opened.Add(service);
        return service;
    }

    private static async Task<UpdateState> WaitAsync(UpdateService service, Func<UpdateState, bool> isReached)
    {
        var token = TestContext.Current.CancellationToken;
        for (var tries = 0; tries < 500; tries++)
        {
            if (service.Current is var state && isReached(state)) return state;
            await Task.Delay(20, token);
        }
        throw new TimeoutException($"Still {service.Current}");
    }

    private static Task<UpdateState> RestAsync(UpdateService service) =>
        WaitAsync(service, s => s.Stage is UpdateStage.Idle or UpdateStage.Available);

    private async Task<UpdateService> OpenWithUpdateAsync()
    {
        var service = Open();
        service.Look();
        await RestAsync(service);
        return service;
    }

    [Fact]
    public async Task A_new_version_is_announced_once_a_day()
    {
        var service = await OpenWithUpdateAsync();
        Assert.True(service.Current is { IsAnnounced: true, Offer.Version: "0.2.0", LastCheck: not null });

        service.Postpone();
        Assert.True(service.Current is { IsAnnounced: false, Stage: UpdateStage.Available });
        _clock.Now += TimeSpan.FromHours(23);
        service.Look();
        Assert.False(service.Current.IsAnnounced);
        Assert.False(Open().Current.IsAnnounced);
        Assert.Single(_server.Requests);

        _clock.Now += TimeSpan.FromHours(1);
        service.Look();
        await RestAsync(service);
        Assert.True(service.Current.IsAnnounced);
        Assert.Equal(2, _server.Requests.Count);
    }

    [Fact]
    public async Task Without_an_answer_the_server_is_left_alone_until_the_next_day()
    {
        _server.Status = 500;
        var service = await OpenWithUpdateAsync();
        Assert.True(service.Current is { Problem: null, LastCheck: null });
        service.Look();
        Open().Look();
        await RestAsync(service);
        Assert.Single(_server.Requests);
    }

    [Fact]
    public async Task Turned_off_nothing_is_asked_unless_the_user_does()
    {
        _settings.Save(_settings.Current with { UpdateChecks = UpdateCheckChoice.Never });
        var service = Open();
        service.Look();
        Assert.Equal(UpdateStage.Idle, service.Current.Stage);

        service.Check();
        await RestAsync(service);
        Assert.Single(_server.Requests);
        Assert.True(service.Current is { IsAnnounced: false, Stage: UpdateStage.Available });
    }

    [Theory]
    [InlineData(UpdateSource.None)]
    [InlineData(UpdateSource.Store)]
    public void Other_copies_never_ask(UpdateSource source)
    {
        var service = Open(source: source);
        service.Look();
        service.Check();
        service.Install();
        Assert.Empty(_server.Requests);
        Assert.Equal(UpdateStage.Idle, service.Current.Stage);
    }

    [Fact]
    public async Task A_failure_is_told_to_who_asked()
    {
        _server.Status = 500;
        var service = Open();
        service.Check();
        await RestAsync(service);
        Assert.Equal(UpdateProblem.CheckFailed, service.Current.Problem);
    }

    [Fact]
    public async Task Nothing_is_downloaded_before_the_user_asks()
    {
        var service = await OpenWithUpdateAsync();
        Assert.All(_server.Requests, r => Assert.StartsWith("/latest", r, StringComparison.Ordinal));
        Assert.Equal(UpdateStage.Available, service.Current.Stage);
    }

    [Fact]
    public async Task It_waits_for_the_end_of_the_prints_then_lets_the_app_close()
    {
        var service = await OpenWithUpdateAsync();
        var ready = new ConcurrentQueue<bool>();
        service.ReadyToInstall += () => ready.Enqueue(service.Close());
        _isBusy = true;
        service.Install();
        await WaitAsync(service, s => s.Stage == UpdateStage.Waiting);
        await Task.Delay(1500, TestContext.Current.CancellationToken);
        Assert.Equal(UpdateStage.Waiting, service.Current.Stage);
        Assert.Empty(ready);

        _isBusy = false;
        await WaitAsync(service, _ => !ready.IsEmpty);
        Assert.True(ready.Single());
        Assert.Equal(1, _held);
        service.Dispose();
        Assert.True(new PrinterApp.Updates.ProgramFiles(_program).TryApply());
        Assert.Equal("new program", await File.ReadAllTextAsync(Path.Combine(_program, "Sample.exe"), TestContext.Current.CancellationToken));

        Assert.True(Open("0.2.0").Current is { IsJustInstalled: true, Problem: null, Offer: null, Stage: UpdateStage.Idle });
        Assert.False(Open("0.2.0").Current.IsJustInstalled);
    }

    [Fact]
    public async Task An_installed_copy_never_gets_the_mark_that_would_move_its_data()
    {
        _server.Package = ReleaseServer.PackageOf(("Sample.exe", "new program"), (DataFolder.PortableMarker, ""));
        _server.Signature = _server.Sign(_server.Name, _server.Package);
        var service = await OpenWithUpdateAsync();
        service.Install();
        await WaitAsync(service, s => s.Stage == UpdateStage.Installing);
        service.Dispose();
        Assert.True(new PrinterApp.Updates.ProgramFiles(_program).TryApply());
        Assert.Equal("new program", await File.ReadAllTextAsync(Path.Combine(_program, "Sample.exe"), TestContext.Current.CancellationToken));
        Assert.DoesNotContain(Directory.GetFiles(_program), f => f.Contains(DataFolder.PortableMarker, StringComparison.Ordinal));
    }

    [Fact]
    public void The_previous_version_stays_until_the_interface_shows()
    {
        var previous = Path.Combine(_program, "Sample.exe.update-old");
        File.WriteAllText(previous, "older program");
        var service = Open();
        Assert.True(File.Exists(previous));
        service.NoteStarted();
        Assert.False(File.Exists(previous));
    }

    [Fact]
    public async Task An_app_closed_while_it_waits_installs_nothing()
    {
        var service = await OpenWithUpdateAsync();
        _isBusy = true;
        service.Install();
        await WaitAsync(service, s => s.Stage == UpdateStage.Waiting);
        Assert.False(service.Close());
        _isBusy = false;
        await RestAsync(service);
        Assert.Equal(0, _held);
        service.Dispose();
        Assert.Null(Open().Current.Problem);
    }

    [Fact]
    public async Task A_version_that_did_not_take_its_place_is_told()
    {
        var service = await OpenWithUpdateAsync();
        service.Install();
        await WaitAsync(service, s => s.Stage == UpdateStage.Installing);
        service.Dispose();
        var next = Open();
        Assert.True(next.Current is { Problem: UpdateProblem.InstallFailed, Stage: UpdateStage.Available });
        next.NoteStarted();
        Assert.Single(Directory.GetFiles(_program));
    }

    [Fact]
    public async Task A_changed_package_is_refused_and_nothing_stays()
    {
        _server.Package[^1] ^= 1;
        var service = await OpenWithUpdateAsync();
        service.Install();
        await RestAsync(service);
        Assert.True(service.Current is { Problem: UpdateProblem.Untrusted, Stage: UpdateStage.Available, IsAnnounced: true });
        service.Dismiss();
        Assert.True(service.Current is { Problem: null, IsAnnounced: false });
        Assert.Single(Directory.GetFiles(_program));
        Assert.False(File.Exists(_data.PathOf("update.zip")));
    }

    [Fact]
    public async Task It_can_be_given_up()
    {
        var hold = new TaskCompletionSource();
        _server.Hold = hold.Task;
        var service = await OpenWithUpdateAsync();
        service.Install();
        Assert.Equal(UpdateStage.Downloading, service.Current.Stage);
        service.Cancel();
        await RestAsync(service);
        hold.SetResult();
        Assert.Null(service.Current.Problem);

        _server.Hold = Task.CompletedTask;
        _isBusy = true;
        service.Install();
        await WaitAsync(service, s => s.Stage == UpdateStage.Waiting);
        service.Cancel();
        await RestAsync(service);
        Assert.Single(Directory.GetFiles(_program));
    }

    public void Dispose()
    {
        foreach (var service in _opened) service.Dispose();
        _server.Dispose();
        _folder.Dispose();
    }
}
