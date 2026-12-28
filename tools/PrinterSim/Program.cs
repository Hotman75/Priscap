using System.Net.Sockets;
using System.Text.Json;
using PrinterApp.PrinterSim;
using PrinterApp.PrinterSim.Announcing;

SimulatorOptions options;
try
{
    options = SimulatorOptions.Parse(args);
}
catch (ArgumentException ex)
{
    Console.Error.WriteLine($"{ex.Message}\n\n{SimulatorOptions.Usage}");
    return 2;
}

using var simulator = new Simulator(options.Ports, folder: options.Output);
MdnsAnnouncer announcer;
try
{
    await simulator.StartAsync(options.Scenarios);
    announcer = new(simulator.Services);
}
catch (Exception ex) when (ex is SocketException or ArgumentException)
{
    Console.Error.WriteLine($"The simulator could not start: {ex.Message}");
    return 1;
}

await using var disposal = announcer;
var oneReplacement = new Lock();
foreach (var device in simulator.Devices)
{
    device.Changed += (_, _) =>
    {
        // Two devices may change at once: the last list must be the newest one.
        lock (oneReplacement) announcer.Replace(simulator.Services);
    };
}

if (options.Output is { } folder)
{
    var ports = simulator.Devices.ToDictionary(d => d.Name, d => d.Port);
    ports["control"] = simulator.Control.Port;
    ports["pid"] = Environment.ProcessId;
    Directory.CreateDirectory(folder);
    File.WriteAllBytes(Path.Combine(folder, "simulator.json"), JsonSerializer.SerializeToUtf8Bytes(ports));
}
foreach (var device in simulator.Devices) Console.WriteLine($"{device.Name,-8} {device.Address}  {device.Scenario.Name}");
Console.WriteLine($"{"control",-8} {simulator.Control.Address}state");

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};
if (options.Duration is { } duration) stop.CancelAfter(duration);
await Task.WhenAny(simulator.Control.StopRequested, Task.Delay(Timeout.Infinite, stop.Token));
await Task.Delay(100); // the answer to the request that stops the simulator leaves first
return 0;
