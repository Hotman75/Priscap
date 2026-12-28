using PrinterApp.PrinterSim.Announcing;
using PrinterApp.PrinterSim.Control;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim;

/// <summary>The three devices and the server that controls them.</summary>
public sealed class Simulator : IDisposable
{
    public Simulator(SimulatorPorts ports, SimulatorTiming? timing = null, string? folder = null)
    {
        timing ??= new();
        Printer = SimulatedDevice.GenericPrinter(ports.Printer, timing, folder);
        Hp = SimulatedDevice.HpOfficejet5740(ports.Hp, timing, folder);
        Scanner = SimulatedDevice.GenericScanner(ports.Scanner, timing);
        Devices = [Printer, Hp, Scanner];
        Control = new(ports.Control, Devices);
    }

    public SimulatedDevice Printer { get; }

    public SimulatedDevice Hp { get; }

    public SimulatedDevice Scanner { get; }

    public IReadOnlyList<SimulatedDevice> Devices { get; }

    public ControlServer Control { get; }

    /// <summary>What the devices that are online announce now.</summary>
    public IReadOnlyList<AnnouncedService> Services => [.. Devices.SelectMany(d => d.Services)];

    /// <param name="scenarios">By name of device; "normal" for the others.</param>
    public async Task StartAsync(IReadOnlyDictionary<string, Scenario>? scenarios = null)
    {
        foreach (var device in Devices) await device.StartAsync(scenarios?.GetValueOrDefault(device.Name));
        Control.Start();
    }

    public void Dispose()
    {
        Control.Dispose();
        foreach (var device in Devices) device.Dispose();
    }
}
