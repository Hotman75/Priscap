using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using PrinterApp.Tests;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>The simulator is reachable from this machine only, and leaves nothing behind.</summary>
public sealed class IsolationTests : SimulatorTest
{
    private static IPEndPoint[] Listeners(params IEnumerable<int> ports) =>
        [.. IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Where(e => ports.Contains(e.Port)).OrderBy(e => e.Port)];

    [Fact]
    public void Every_port_is_open_on_the_loopback_address_only()
    {
        int[] ports = [.. Simulator.Devices.Select(d => d.Port).Append(Simulator.Control.Port).Order()];
        Assert.Equal(ports.Select(p => new IPEndPoint(IPAddress.Loopback, p)), Listeners(ports));
        Simulator.Dispose();
        Assert.Empty(Listeners(ports));
    }

    [Fact]
    public void Nobody_can_share_a_port_of_the_simulator()
    {
        using var other = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        other.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        Assert.Throws<SocketException>(() => other.Bind(new IPEndPoint(IPAddress.Loopback, Simulator.Printer.Port)));
    }

    [Fact]
    public async Task The_program_publishes_its_ports_and_stops_when_asked()
    {
        using var folder = new TemporaryFolder();
        var program = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "PrinterApp.PrinterSim.exe" : "PrinterApp.PrinterSim");
        string[] arguments = ["--control-port", "0", "--printer-port", "0", "--hp-port", "0", "--scanner-port", "0", "--duration", "60", "--output", folder.Root];
        using var process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true })!;
        string? line;
        do line = await process.StandardOutput.ReadLineAsync(Cancel);
        while (line?.StartsWith("control", StringComparison.Ordinal) == false);

        var ports = JsonSerializer.Deserialize<Dictionary<string, int>>(await File.ReadAllBytesAsync(folder["simulator.json"], Cancel))!;
        Assert.Equal(process.Id, ports["pid"]);
        await Http.PostAsync(new Uri($"http://127.0.0.1:{ports["control"]}/stop"), null, Cancel);
        await process.WaitForExitAsync(Cancel).WaitAsync(TimeSpan.FromSeconds(10), Cancel);
        Assert.Equal(0, process.ExitCode);
        Assert.Empty(Listeners(ports.Where(p => p.Key != "pid").Select(p => p.Value)));
    }
}
