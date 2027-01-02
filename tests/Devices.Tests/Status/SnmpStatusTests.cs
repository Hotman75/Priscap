using System.Net;
using PrinterApp.Devices.Status;
using PrinterApp.Snmp.Tests;

namespace PrinterApp.Devices.Tests.Status;

/// <summary>Printers that only answer over SNMP.</summary>
public sealed class SnmpStatusTests
{
    private const string Printer = "1.3.6.1.2.1.25.3.5.1", Device = "1.3.6.1.2.1.25.3.2.1.5.1",
        Trays = "1.3.6.1.2.1.43.8.2.1", Supplies = "1.3.6.1.2.1.43.11.1.1", Colorant = "1.3.6.1.2.1.43.12.1.1.4.1",
        Alerts = "1.3.6.1.2.1.43.18.1.1";

    [Theory]
    [InlineData(3, 2, 0x00, PrinterState.Ready, null)]
    [InlineData(1, 3, 0x20, PrinterState.Ready, ConditionKind.SupplyLow)] // asleep
    [InlineData(4, 2, 0x00, PrinterState.Busy, null)]
    [InlineData(1, 5, 0x40, PrinterState.Stopped, ConditionKind.PaperEmpty)]
    [InlineData(1, 5, 0x04, PrinterState.Stopped, ConditionKind.PaperJam)]
    [InlineData(1, 5, 0x08, PrinterState.Stopped, ConditionKind.CoverOpen)]
    [InlineData(1, 5, 0x10, PrinterState.Stopped, ConditionKind.SupplyEmpty)]
    [InlineData(1, 5, 0x20, PrinterState.Stopped, ConditionKind.Other)] // low toner does not stop: the cause is elsewhere
    [InlineData(1, 5, 0x00, PrinterState.Stopped, ConditionKind.Other)]
    [InlineData(1, 3, 0x02, PrinterState.Stopped, ConditionKind.Offline)]
    [InlineData(1, 3, 0x42, PrinterState.Stopped, ConditionKind.Offline)] // off line, and no paper by the way
    [InlineData(3, 2, 0x04, PrinterState.Stopped, ConditionKind.PaperJam)] // says it is ready with a jam
    [InlineData(1, 5, 0x48, PrinterState.Stopped, ConditionKind.CoverOpen)] // the open door comes before the paper
    public async Task Its_state_and_its_main_condition_are_read(int activity, int device, byte errors, PrinterState state, ConditionKind? kind)
    {
        using var responder = Answering(activity, device, errors);
        var status = await ReadAsync(responder);

        Assert.Equal(state, status.State);
        Assert.Equal(kind, status.Conditions.Count > 0 ? status.Conditions[0].Kind : null);
        if (state == PrinterState.Stopped) Assert.Equal(ConditionSeverity.Blocking, status.Conditions[0].Severity);
        else Assert.DoesNotContain(status.Conditions, c => c.Severity == ConditionSeverity.Blocking);
    }

    [Fact]
    public async Task Its_trays_and_supplies_are_read()
    {
        using var responder = Answering(3, 2, 0);
        AddTray(responder, 1, "Tray 1", unit: 4, length: 297_000, width: 210_000, maximum: 250, level: 100, state: 0);
        AddTray(responder, 2, "Tray 2", unit: 3, length: 5_828, width: 4_134, maximum: 50, level: 0, state: 0);
        responder.With($"{Colorant}.1", "black");
        AddSupply(responder, 1, "Black Cartridge S/N:XX0000", colorant: 1, supplyClass: 3, type: 21, unit: 7, maximum: 2_000, level: 100);
        AddSupply(responder, 2, "Waste Toner Box", colorant: 0, supplyClass: 4, type: 4, unit: 19, maximum: 100, level: 5);
        AddSupply(responder, 3, "Drum", colorant: 0, supplyClass: 3, type: 9, unit: 7, maximum: -2, level: -2);

        var status = await ReadAsync(responder);

        Assert.Equal([(TrayState.Available, 40, false), (TrayState.Empty, 0, true)], status.Trays.Select(t => (t.State, t.Percent!.Value, t.IsForPhotos)));
        Assert.Equal(
            [("Black Cartridge", SupplyKind.Toner, 5, SupplyState.Low), ("Waste Toner Box", SupplyKind.Waste, 95, SupplyState.Low), ("Drum", SupplyKind.Drum, null, SupplyState.Unknown)],
            status.Supplies.Select(s => (s.Name, s.Kind, s.Percent, s.State)));
        Assert.Equal(["#000000"], status.Supplies[0].Colors);
    }

    [Fact]
    public async Task Levels_that_are_all_zero_are_not_believed()
    {
        using var responder = Answering(3, 2, 0);
        for (var i = 1; i <= 2; i++) AddSupply(responder, i, $"Cartridge {i}", colorant: 0, supplyClass: 3, type: 6, unit: 19, maximum: 100, level: 0);

        Assert.All((await ReadAsync(responder)).Supplies, s => Assert.Equal((null, SupplyState.Unknown), (s.Percent, s.State)));
    }

    [Fact]
    public async Task Zeros_next_to_an_unknown_level_are_not_believed_either()
    {
        using var responder = Answering(3, 2, 0);
        AddSupply(responder, 1, "Black", colorant: 0, supplyClass: 3, type: 6, unit: 19, maximum: 100, level: 0);
        AddSupply(responder, 2, "Color", colorant: 0, supplyClass: 3, type: 6, unit: 19, maximum: 100, level: -2);
        AddSupply(responder, 3, "Waste", colorant: 0, supplyClass: 4, type: 8, unit: 19, maximum: 100, level: 60);

        Assert.Equal([null, null, 40], (await ReadAsync(responder)).Supplies.Select(s => s.Percent));
    }

    [Theory]
    [InlineData(1, PrinterState.Unreachable)] // a column takes two questions: its value, then its end
    [InlineData(2, PrinterState.Unknown)]
    [InlineData(8, PrinterState.Stopped)]
    public async Task A_device_that_stops_answering_keeps_what_it_said(int answers, PrinterState state)
    {
        using var responder = new SnmpResponder { SilentAfter = answers }.With(Device, 5).With($"{Printer}.1.1", 1).With($"{Printer}.2.1", [(byte)0x04]);
        AddTray(responder, 1, "Tray 1", unit: 4, length: 297_000, width: 210_000, maximum: 250, level: 100, state: 0);

        var status = await ReadAsync(responder);

        Assert.Equal(state, status.State);
        if (state == PrinterState.Stopped) Assert.Equal(ConditionKind.PaperJam, status.Conditions[0].Kind);
    }

    [Fact]
    public async Task A_device_that_is_not_a_printer_has_no_state()
    {
        using var responder = new SnmpResponder().With("1.3.6.1.2.1.1.1.0", "A router");

        Assert.Equal(PrinterState.Unknown, (await ReadAsync(responder)).State);
    }

    [Theory]
    [InlineData(0x00, "Fuser error 50.4")]
    [InlineData(0x04, null)] // a jam: its words would add nothing
    public async Task Its_first_critical_alert_is_read_when_the_cause_is_not_known(byte errors, string? expected)
    {
        using var responder = Answering(1, 5, errors);
        AddAlert(responder, 1, severity: 4, "Toner is low");
        AddAlert(responder, 2, severity: 3, "Fuser error 50.4");
        AddAlert(responder, 3, severity: 3, "Something else");

        Assert.Equal(expected, (await ReadAsync(responder)).Message);
    }

    [Fact]
    public async Task An_alert_that_is_not_in_utf_8_is_readable()
    {
        using var responder = Answering(1, 5, 0).With($"{Alerts}.2.1.1", 3).With($"{Alerts}.8.1.1", System.Text.Encoding.Latin1.GetBytes("Capot arrière ouvert"));

        Assert.Equal("Capot arrière ouvert", (await ReadAsync(responder)).Message);
    }

    private static void AddAlert(SnmpResponder responder, int row, int severity, string text) =>
        responder.With($"{Alerts}.2.1.{row}", severity).With($"{Alerts}.8.1.{row}", text);

    private static SnmpResponder Answering(int activity, int device, byte errors) =>
        new SnmpResponder().With(Device, device).With($"{Printer}.1.1", activity).With($"{Printer}.2.1", [errors]);

    private static void AddTray(SnmpResponder responder, int row, string name, int unit, int length, int width, int maximum, int level, int state) => responder
        .With($"{Trays}.3.1.{row}", unit).With($"{Trays}.4.1.{row}", length).With($"{Trays}.5.1.{row}", width)
        .With($"{Trays}.9.1.{row}", maximum).With($"{Trays}.10.1.{row}", level).With($"{Trays}.11.1.{row}", state).With($"{Trays}.13.1.{row}", name);

    private static void AddSupply(SnmpResponder responder, int row, string name, int colorant, int supplyClass, int type, int unit, int maximum, int level) => responder
        .With($"{Supplies}.3.1.{row}", colorant).With($"{Supplies}.4.1.{row}", supplyClass).With($"{Supplies}.5.1.{row}", type).With($"{Supplies}.6.1.{row}", name)
        .With($"{Supplies}.7.1.{row}", unit).With($"{Supplies}.8.1.{row}", maximum).With($"{Supplies}.9.1.{row}", level);

    private static Task<PrinterStatus> ReadAsync(SnmpResponder responder) =>
        new PrinterStatusReader(null, IPAddress.Loopback, snmp: responder.Options).ReadAsync(TestContext.Current.CancellationToken);
}
