using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using PrinterApp.Devices.Status;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.PrinterSim.Scenarios;
using PrinterApp.PrinterSim.Tests;
using PrinterApp.Snmp.Tests;

namespace PrinterApp.Devices.Tests.Status;

/// <summary>Each thing that can happen to a printer, told by a generic one and by a real one that was recorded.</summary>
public sealed class SimulatedStatusTests : SimulatorTest
{
    [Fact]
    public async Task A_quiet_printer_is_ready()
    {
        var status = await ReadAsync("printer", Scenario.Normal);

        Assert.Equal(PrinterState.Ready, status.State);
        Assert.Empty(status.Conditions);
        Assert.True(status.AcceptsJobs);
        Assert.Equal([80, 70], status.Supplies.Select(s => s.Percent));
        Assert.All(status.Supplies, s => Assert.Equal((SupplyKind.Ink, SupplyState.Good), (s.Kind, s.State)));
        Assert.Equal(["#00FFFF", "#FF00FF", "#FFFF00"], status.Supplies[1].Colors);
    }

    [Fact]
    public async Task A_real_printer_with_an_empty_photo_tray_is_ready()
    {
        var status = await ReadAsync("hp", Scenario.Normal);

        Assert.Equal(PrinterState.Ready, status.State);
        Assert.Equal(["InputTray1", "InputTray2"], status.Trays.Select(t => t.Name));
        Assert.Equal((210_000, 297_000, false), (status.Trays[0].Width, status.Trays[0].Length, status.Trays[0].IsForPhotos));
        Assert.True(status.Trays[1].IsForPhotos);
        var paper = Assert.Single(status.Conditions, c => c.Kind == ConditionKind.PaperEmpty);
        Assert.Equal(ConditionSeverity.Information, paper.Severity);
        Assert.Equal([1], paper.Subjects);
        var ink = Assert.Single(status.Conditions, c => c.Kind == ConditionKind.SupplyLow);
        Assert.Equal((ConditionSeverity.Attention, 0), (ink.Severity, Assert.Single(ink.Subjects)));
        Assert.Equal([SupplyState.Low, SupplyState.Good], status.Supplies.Select(s => s.State));
    }

    [Theory]
    [InlineData("printer")]
    [InlineData("hp")]
    public async Task Without_paper_it_stops_and_says_so(string device)
    {
        var status = await ReadAsync(device, Scenario.TrayEmpty);

        Assert.Equal(PrinterState.Stopped, status.State);
        Assert.Equal((ConditionKind.PaperEmpty, ConditionSeverity.Blocking, true), First(status));
    }

    [Theory]
    [InlineData("printer")]
    [InlineData("hp")]
    public async Task A_paper_jam_stops_it(string device)
    {
        var status = await ReadAsync(device, Scenario.Jam);

        Assert.Equal(PrinterState.Stopped, status.State);
        Assert.Equal((ConditionKind.PaperJam, ConditionSeverity.Blocking, true), First(status));
    }

    [Fact]
    public async Task Low_ink_alone_stops_nothing()
    {
        var status = await ReadAsync("printer", Scenario.InkLow);

        Assert.Equal(PrinterState.Ready, status.State);
        Assert.Equal((ConditionKind.SupplyLow, ConditionSeverity.Attention, true), First(status));
        Assert.Equal([0], status.Conditions[0].Subjects);
    }

    /// <summary>Recorded: it waited for an answer about its ink on its own screen, and only said "other-error" and "no paper".</summary>
    [Fact]
    public async Task A_real_printer_stopped_by_an_alert_it_does_not_name_is_not_said_to_lack_paper()
    {
        var status = await ReadAsync("hp", Scenario.InkLow);

        Assert.Equal(PrinterState.Stopped, status.State);
        Assert.Equal((ConditionKind.Other, ConditionSeverity.Blocking, false), First(status));
        Assert.Contains(status.Conditions, c => c.Kind == ConditionKind.SupplyLow);
        Assert.DoesNotContain(status.Conditions, c => c is { Kind: ConditionKind.PaperEmpty, Severity: not ConditionSeverity.Information });
    }

    /// <summary>The same recordings, with the page where it tells more than IPP.</summary>
    [Fact]
    public async Task A_real_printer_that_waits_for_an_answer_about_its_ink_says_so_on_its_own_page()
    {
        var status = await ReadAsync("hp", Scenario.InkLow, "HP Officejet 5740 series");

        Assert.Equal(PrinterState.Stopped, status.State);
        Assert.Equal((ConditionKind.SupplyToConfirm, ConditionSeverity.Blocking, true), First(status));
        Assert.Equal([0], status.Conditions[0].Subjects);
        Assert.DoesNotContain(status.Conditions, c => c.Kind is ConditionKind.Other or ConditionKind.SupplyLow);
    }

    /// <summary>As recorded: it stops with nothing clear, and its IPP message is empty.</summary>
    [Fact]
    public async Task What_it_only_says_by_snmp_is_read_too()
    {
        using var talking = new SnmpResponder().With("1.3.6.1.2.1.43.18.1.1.2.1.1", 3).With("1.3.6.1.2.1.43.18.1.1.8.1.1", "Odd noise");

        Assert.Equal("Odd noise", (await ReadAsync("hp", Scenario.InkLow, snmp: talking)).Message);
        Assert.Null((await ReadAsync("hp", Scenario.TrayEmpty, snmp: talking)).Message);
    }

    /// <summary>Its page takes the call and never answers.</summary>
    [Fact]
    public async Task A_page_that_stays_silent_changes_nothing_and_is_not_waited_for()
    {
        using var mute = new TcpListener(IPAddress.Loopback, 0);
        mute.Start();
        var watch = Stopwatch.StartNew();

        var status = await ReadAsync("hp", Scenario.InkLow, "HP Officejet 5740 series", ((IPEndPoint)mute.LocalEndpoint).Port);

        Assert.InRange(watch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(9));
        Assert.Equal((ConditionKind.Other, ConditionSeverity.Blocking, false), First(status));
        Assert.Contains(status.Conditions, c => c.Kind == ConditionKind.SupplyLow);
    }

    [Fact]
    public async Task A_clear_reason_is_kept_as_it_is()
    {
        var status = await ReadAsync("hp", Scenario.Jam, "HP Officejet 5740 series");

        Assert.Equal((ConditionKind.PaperJam, ConditionSeverity.Blocking, true), First(status));
    }

    [Theory]
    [InlineData("printer")]
    [InlineData("hp")]
    public async Task It_tells_when_it_works(string device) => Assert.Equal(PrinterState.Busy, (await ReadAsync(device, Scenario.Busy)).State);

    [Theory]
    [InlineData("printer")]
    [InlineData("hp")]
    public async Task A_printer_that_is_off_is_unreachable(string device)
    {
        var status = await ReadAsync(device, Scenario.Offline);

        Assert.Equal(PrinterState.Unreachable, status.State);
        Assert.Empty(status.Conditions);
    }

    [Fact]
    public async Task A_stop_without_a_known_cause_comes_with_the_words_of_the_printer()
    {
        var status = await ReadAsync("printer", Scenario.Unfamiliar);

        Assert.Equal((PrinterState.Stopped, ConditionKind.Other), (status.State, status.Conditions[0].Kind));
        Assert.Equal("Waste ink pad near end of life", status.Message);
    }

    private static (ConditionKind Kind, ConditionSeverity Severity, bool IsCertain) First(PrinterStatus status) =>
        (status.Conditions[0].Kind, status.Conditions[0].Severity, status.Conditions[0].IsCertain);

    private async Task<PrinterStatus> ReadAsync(string name, Scenario scenario, string? hpModel = null, int? hpPort = null, SnmpResponder? snmp = null)
    {
        var device = Simulator.Devices.Single(d => d.Name == name);
        await device.ChangeAsync(scenario);
        // Nobody answers there: a printer without SNMP.
        using var silent = new SnmpResponder { Lost = int.MaxValue };
        var address = new UriBuilder(device.Address) { Scheme = "ipp", Path = "ipp/print" }.Uri;
        var options = ServiceAddresses.IppOptions(new ProbeOptions { ConnectTimeout = TimeSpan.FromSeconds(2) });
        return await new PrinterStatusReader(address, IPAddress.Loopback, options, (snmp ?? silent).Options,
            hp: hpModel is null ? null : new(device.Address.Host, hpModel, [new(ServiceType.Escl, hpPort ?? device.Address.Port, null, DiscoveredService.NoText)])).ReadAsync(Cancel);
    }
}
