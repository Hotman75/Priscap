using System.Net;
using System.Net.Sockets;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Tests;

public sealed class ScenarioChangeTests
{
    private static readonly SimulatorTiming Impatient = new() { ReopenedPort = TimeSpan.Zero };

    [Fact]
    public async Task A_change_that_fails_leaves_the_device_as_it_was()
    {
        // Long enough for the system to release a port that was just closed.
        using var device = SimulatedDevice.GenericPrinter(0, new() { ReopenedPort = TimeSpan.FromSeconds(1) });
        await device.StartAsync();
        await device.ChangeAsync(Scenario.Offline);
        var changes = 0;
        device.Changed += (_, _) => changes++;

        using (var other = new TcpListener(IPAddress.Loopback, device.Port) { ExclusiveAddressUse = true })
        {
            other.Start();
            await Assert.ThrowsAsync<SocketException>(() => device.ChangeAsync(Scenario.Jam));
        }
        Assert.Equal((Scenario.Offline, false, 0), (device.Scenario, device.IsOnline, changes));

        await device.ChangeAsync(Scenario.Jam);
        Assert.Equal((Scenario.Jam, true, 1), (device.Scenario, device.IsOnline, changes));
    }

    [Fact]
    public async Task A_change_waits_for_the_handlers_of_the_previous_one()
    {
        var cancel = TestContext.Current.CancellationToken;
        using var device = SimulatedDevice.GenericPrinter(0, Impatient);
        await device.StartAsync();
        using var entered = new SemaphoreSlim(0);
        using var leave = new ManualResetEventSlim();
        var seen = new List<Scenario>();
        device.Changed += (_, _) =>
        {
            entered.Release();
            leave.Wait(TimeSpan.FromSeconds(30), cancel);
            seen.Add(device.Scenario);
        };
        var first = Task.Run(() => device.ChangeAsync(Scenario.Jam), cancel);
        await entered.WaitAsync(cancel);
        var second = device.ChangeAsync(Scenario.Busy); // runs here as far as it can
        Assert.Equal((Scenario.Jam, false), (device.Scenario, second.IsCompleted));
        leave.Set();
        await Task.WhenAll(first, second);
        Assert.Equal([Scenario.Jam, Scenario.Busy], seen);
    }
}
