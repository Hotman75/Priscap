using System.Globalization;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim;

/// <summary>The command line.</summary>
public sealed record SimulatorOptions
{
    public const string Usage = """
        Simulates two printers and two scanners on this machine only (127.0.0.1).

          --control-port, --printer-port, --hp-port, --scanner-port <number>
                                        8630, 8631, 8632 and 8633 by default; 0 for any free port
          --scenario <device>=<name>    what happens to a device at the start; may be repeated
                                        devices: printer, hp, scanner
                                        scenarios: normal, tray-empty, ink-low, jam, feeder-misfeed, busy, offline,
                                        page-password, page-renamed, page-secure
          --output <folder>             writes the received documents, their pages, and the ports in use
          --duration <seconds>          stops after this time

        To change a scenario: POST /scenario/<device>/<name> on the control port. To stop: Ctrl+C, or POST /stop.
        """;

    public SimulatorPorts Ports { get; init; } = SimulatorPorts.Usual;

    public IReadOnlyDictionary<string, Scenario> Scenarios { get; init; } = new Dictionary<string, Scenario>();

    public string? Output { get; init; }

    public TimeSpan? Duration { get; init; }

    /// <exception cref="ArgumentException">An option is unknown or its value is invalid.</exception>
    public static SimulatorOptions Parse(IReadOnlyList<string> arguments)
    {
        var options = new SimulatorOptions();
        var scenarios = new Dictionary<string, Scenario>();
        for (var i = 0; i < arguments.Count; i += 2)
        {
            var name = arguments[i];
            if (i + 1 == arguments.Count) throw new ArgumentException($"\"{name}\" needs a value.");
            var value = arguments[i + 1];
            var ports = options.Ports;
            options = name switch
            {
                "--control-port" => options with { Ports = ports with { Control = Port(value) } },
                "--printer-port" => options with { Ports = ports with { Printer = Port(value) } },
                "--hp-port" => options with { Ports = ports with { Hp = Port(value) } },
                "--scanner-port" => options with { Ports = ports with { Scanner = Port(value) } },
                "--output" => options with { Output = value },
                "--duration" => options with { Duration = Seconds(value) },
                "--scenario" => options,
                _ => throw new ArgumentException($"\"{name}\" is not an option."),
            };
            if (name != "--scenario") continue;
            var (device, scenario) = Choice(value);
            scenarios[device] = scenario;
        }
        return options with { Scenarios = scenarios };
    }

    private static int Port(string value) =>
        ushort.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var port)
            ? port : throw new ArgumentException($"\"{value}\" is not a port.");

    private static TimeSpan Seconds(string value) =>
        double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds) && seconds <= int.MaxValue / 1000
            ? TimeSpan.FromSeconds(seconds) : throw new ArgumentException($"\"{value}\" is not a duration.");

    private static (string Device, Scenario Scenario) Choice(string value) =>
        value.Split('=') is [("printer" or "hp" or "scanner") and var device, var name] && Scenario.Find(name) is { } scenario
            ? (device, scenario) : throw new ArgumentException($"\"{value}\" is not a device and a scenario.");
}
