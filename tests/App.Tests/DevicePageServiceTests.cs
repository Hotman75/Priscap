using System.Collections.Concurrent;
using PrinterApp.App.DevicePages;
using PrinterApp.App.Printers;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Discovery.Probing;
using PrinterApp.PrinterSim.Tests;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

/// <summary>The page of a printer, with a window that only notes what it is asked.</summary>
public sealed class DevicePageServiceTests : SimulatorTest, IDevicePageView
{
    private readonly TemporaryFolder _folder = new();
    private readonly ConcurrentQueue<string> _asked = new();
    private readonly ConcurrentQueue<DevicePageState> _told = new();
    private readonly PrintersService _printers;
    private readonly TrustedCertificates _trusted;
    private readonly DevicePageService _service;
    private volatile DevicePageTarget? _target;

    public DevicePageServiceTests()
    {
        _printers = new(new DataFolder(_folder.Root), new ContentStore(), new DeviceNetwork(a => new AddressSource(a), () => [], () => []), _ => { });
        _trusted = new(new DataFolder(_folder.Root), _ => { });
        _service = new(_printers, this, _trusted, _ => { });
        _service.Changed += _told.Enqueue;
    }

    void IDevicePageView.Open(DevicePageTarget target)
    {
        _target = target;
        _asked.Enqueue("open");
    }

    void IDevicePageView.Place(DevicePagePlace place) => _asked.Enqueue($"place {place.Visit}");

    void IDevicePageView.Close() => _asked.Enqueue("close");

    protected override void Dispose(bool isDisposing)
    {
        _service.Dispose();
        _printers.Dispose();
        _folder.Dispose();
        base.Dispose(isDisposing);
    }

    [Fact]
    public async Task The_page_opens_at_the_printer_and_may_go_nowhere_else()
    {
        var target = await OpenAsync("a");

        Assert.Equal("127.0.0.1", target.Address.Host);
        Assert.Contains("127.0.0.1", target.Hosts);
        target.Watcher.Shown(new(target.Address, "sleep?session=secret"));
        var state = _told.Last();
        Assert.Equal(DevicePagePhase.Shown, state.Phase);
        Assert.EndsWith("/sleep", state.Address, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_place_given_before_the_page_is_kept_for_it()
    {
        _service.Place(PlaceOf("a"));
        await OpenAsync("a");
        await UntilAsync(() => _asked.Count == 2);

        Assert.Equal(["open", "place a"], _asked);
        _service.Place(PlaceOf("old"));
        Assert.Equal(2, _asked.Count);
    }

    [Fact]
    public async Task A_screen_left_before_it_opened_opens_nothing()
    {
        var id = await AddAsync();
        _service.Close("a");

        Assert.Equal(DevicePagePhase.Stopped, _service.Open("a", id).Phase);
        Assert.Empty(_asked);
        Assert.Equal(DevicePagePhase.Opening, _service.Open("b", id).Phase);
    }

    [Fact]
    public async Task What_a_page_says_once_left_is_not_told()
    {
        var old = await OpenAsync("a");
        _service.Close("other");
        Assert.DoesNotContain("close", _asked);
        _service.Close("a");
        Assert.Equal("close", _asked.Last());
        var told = _told.Count;
        old.Watcher.Shown(old.Address);
        old.Watcher.Stopped();

        Assert.Equal(told, _told.Count);
    }

    [Fact]
    public async Task A_certificate_is_accepted_by_the_user_only_and_for_this_printer()
    {
        var target = await OpenAsync("a");
        Assert.False(target.Watcher.IsTrusted("aa"));
        target.Watcher.Unverified("aa");
        Assert.Equal((DevicePagePhase.Unverified, false), (_told.Last().Phase, _told.Last().HasNewCertificate));

        _service.Trust("other", "aa");
        // Another certificate came while the user was reading.
        _service.Trust("a", "bb");
        Assert.False(target.Watcher.IsTrusted("aa") || target.Watcher.IsTrusted("bb"));
        _service.Trust("a", "aa");
        Assert.True(target.Watcher.IsTrusted("aa"));
        Assert.False(target.Watcher.IsTrusted("bb"));
        Assert.Equal(2, _asked.Count(a => a == "open"));
        Assert.Equal("aa", new TrustedCertificates(new DataFolder(_folder.Root), _ => { }).Of(Guid.Parse(_printers.Current.Printers.Single().Id)));

        target.Watcher.Unverified("bb");
        Assert.True(_told.Last().HasNewCertificate);
    }

    [Fact]
    public async Task A_printer_taken_out_takes_its_certificate_along()
    {
        var target = await OpenAsync("a");
        target.Watcher.Unverified("aa");
        _service.Trust("a", "aa");
        var id = _printers.Current.Printers.Single().Id;
        _printers.Remove(id);

        Assert.Null(_trusted.Of(Guid.Parse(id)));
        Assert.Equal(BridgeErrorCodes.PrinterGone, Assert.Throws<BridgeException>(() => _service.Open("b", id)).Code);
    }

    [Fact]
    public async Task What_was_refused_is_told_and_forgotten_on_the_next_page()
    {
        var target = await OpenAsync("a");
        target.Watcher.Shown(target.Address);
        target.Watcher.Refused(DevicePageRefusal.Link);
        Assert.Equal((DevicePagePhase.Shown, DevicePageRefusal.Link), (_told.Last().Phase, _told.Last().Refused));
        target.Watcher.Shown(target.Address);

        Assert.Null(_told.Last().Refused);
    }

    [Fact]
    public async Task A_page_that_leaves_at_once_did_not_answer_and_it_is_said_why()
    {
        var target = await OpenAsync("a");
        target.Watcher.Refused(DevicePageRefusal.Link);

        Assert.Equal((DevicePagePhase.NoAnswer, DevicePageRefusal.Link), (_told.Last().Phase, _told.Last().Refused));
    }

    [Fact]
    public async Task A_certificate_is_no_longer_to_be_accepted_once_the_page_failed()
    {
        var target = await OpenAsync("a");
        target.Watcher.Unverified("aa");
        target.Watcher.Failed();
        Assert.Null(_told.Last().Certificate);
        _service.Trust("a", "aa");

        Assert.False(target.Watcher.IsTrusted("aa"));
    }

    [Fact]
    public async Task A_name_and_a_password_written_in_an_address_are_not_shown()
    {
        var target = await OpenAsync("a");
        target.Watcher.Shown(new(target.Address.AbsoluteUri.Replace("://", "://admin:secret@", StringComparison.Ordinal)));

        Assert.Equal(DevicePagePhase.Shown, _told.Last().Phase);
        Assert.DoesNotContain("secret", _told.Last().Address, StringComparison.Ordinal);
        Assert.DoesNotContain("admin", _told.Last().Address, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_page_counts_as_open_until_it_is_left()
    {
        Assert.False(_service.IsOpen);
        await OpenAsync("a");
        Assert.True(_service.IsOpen);
        _service.Close("a");

        Assert.False(_service.IsOpen);
    }

    private static DevicePagePlace PlaceOf(string visit) => new(visit, 10, 20, 300, 400, 1, false);

    private async Task<string> AddAsync() =>
        await _printers.AddAtAsync($"127.0.0.1:{Simulator.Devices.Single(d => d.Name == "hp").Port}", Cancel);

    private async Task<DevicePageTarget> OpenAsync(string visit)
    {
        Assert.Equal(DevicePagePhase.Opening, _service.Open(visit, await AddAsync()).Phase);
        await UntilAsync(() => _target is not null);
        return _target!;
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(20));
        while (!condition()) await Task.Delay(20, limit.Token);
    }
}
