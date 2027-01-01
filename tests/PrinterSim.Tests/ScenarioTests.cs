using System.Net;
using System.Text.Json;
using System.Xml.Linq;
using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Tests;

public sealed class ScenarioTests : SimulatorTest
{
    private SimulatedDevice Device(string name) => Simulator.Devices.Single(d => d.Name == name);

    private Task ChangeAsync(string device, string scenario) => Device(device).ChangeAsync(Scenario.Find(scenario)!);

    private Task<HttpResponseMessage> ControlAsync(string path) => Http.PostAsync(new Uri(Simulator.Control.Address, path), null, Cancel);

    [Theory]
    [InlineData("printer", "tray-empty", "media-empty-error", null)]
    [InlineData("printer", "jam", "media-jam-error", null)]
    [InlineData("hp", "tray-empty", "media-empty-error", "trayEmptyOrOpen")]
    [InlineData("hp", "jam", "media-jam-error", "jamInPrinter")]
    [InlineData("hp", "ink-low", "other-error", "cartridgeVeryLow")]
    public async Task A_fault_holds_the_jobs_until_it_is_solved(string device, string scenario, string reason, string? category)
    {
        await ChangeAsync(device, scenario);
        var client = Client(device);
        var printer = await client.PrinterAsync();
        Assert.Equal(["5"], printer.Texts("printer-state"));
        Assert.Contains(reason, printer.Texts("printer-state-reasons"));
        if (category is not null)
        {
            var status = XElement.Parse(await Http.GetStringAsync(new Uri(Device(device).Address, "DevMgmt/ProductStatusDyn.xml"), Cancel));
            Assert.Contains(category, status.Descendants().Where(e => e.Name.LocalName == "StatusCategory").Select(e => e.Value));
        }

        var job = await client.PrintAsync(TestPages.Small);
        await client.WaitAsync(job, IppAnswers.Pending, j => j.Texts("job-state-reasons") is ["printer-stopped"]);
        Assert.Equal(["1"], (await client.PrinterAsync()).Texts("queued-job-count"));
        await ChangeAsync(device, "normal");
        await client.WaitAsync(job, IppAnswers.Completed);
    }

    [Theory]
    [InlineData("page-password", HttpStatusCode.Unauthorized)]
    [InlineData("page-renamed", HttpStatusCode.Redirect)]
    [InlineData("page-secure", HttpStatusCode.Redirect)]
    public async Task The_page_of_a_printer_can_be_hard_to_open(string scenario, HttpStatusCode expected)
    {
        await ChangeAsync("hp", scenario);
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, ServerCertificateCustomValidationCallback = (_, _, _, _) => true });
        using var answer = await client.GetAsync(Device("hp").Address, Cancel);
        Assert.Equal(expected, answer.StatusCode);
        if (scenario == "page-secure") Assert.Contains("Simulated printer", await client.GetStringAsync(answer.Headers.Location, Cancel));

        Assert.Equal(["3"], (await Client("hp").PrinterAsync()).Texts("printer-state"));
    }

    [Fact]
    public async Task Low_ink_is_only_a_warning_on_the_generic_printer()
    {
        await ChangeAsync("printer", "ink-low");
        var printer = await Client("printer").PrinterAsync();
        Assert.Equal(["3"], printer.Texts("printer-state"));
        Assert.Equal(["2", "70"], printer.Texts("marker-levels"));
        await Client("printer").WaitAsync(await Client("printer").PrintAsync(TestPages.Small), IppAnswers.Completed);
    }

    [Fact]
    public async Task A_fault_can_happen_in_the_middle_of_a_job()
    {
        var client = Client("printer");
        var job = await client.PrintAsync(TestPages.Small, job: new IppAttributes().Add("copies", IppValue.Integer(20)));
        await client.WaitAsync(job, IppAnswers.Processing);
        await ChangeAsync("printer", "jam");
        await client.WaitAsync(job, IppAnswers.Stopped);
        await ChangeAsync("printer", "normal");
        Assert.Equal(["20"], (await client.WaitAsync(job, IppAnswers.Completed)).Texts("job-impressions-completed"));
    }

    [Fact]
    public async Task A_job_can_be_cancelled_during_a_fault()
    {
        await ChangeAsync("hp", "tray-empty");
        var client = Client("hp");
        var job = await client.PrintAsync(TestPages.Small);
        Assert.Equal(IppStatus.Ok, (await client.SendAsync(IppOperation.CancelJob, IppTestClient.JobId(job))).Status());
        await client.WaitAsync(job, IppAnswers.Canceled);
        await ChangeAsync("hp", "normal");
        await client.WaitAsync(await client.PrintAsync(TestPages.Small), IppAnswers.Completed);
    }

    [Theory]
    [InlineData("printer")]
    [InlineData("hp")]
    public async Task A_busy_printer_refuses_jobs_but_still_checks_them(string device)
    {
        await ChangeAsync(device, "busy");
        var client = Client(device);
        Assert.Equal(["4"], (await client.PrinterAsync()).Texts("printer-state"));
        Assert.Equal(IppStatus.Busy, (await client.SendAsync(IppOperation.PrintJob, IppTestClient.Pwg, document: TestPages.Small)).Status());
        Assert.Equal(IppStatus.Ok, (await client.SendAsync(IppOperation.ValidateJob, IppTestClient.Pwg)).Status());
    }

    [Theory]
    [InlineData("printer", "ipp/print", HttpStatusCode.MethodNotAllowed)]
    [InlineData("hp", "eSCL/ScannerStatus", HttpStatusCode.OK)]
    [InlineData("scanner", "eSCL/ScannerStatus", HttpStatusCode.OK)]
    public async Task An_offline_device_closes_its_port_and_finds_it_again(string device, string path, HttpStatusCode status)
    {
        var address = new Uri(Device(device).Address, path);
        Assert.Equal(status, (await Http.GetAsync(address, Cancel)).StatusCode);
        await ChangeAsync(device, "offline");
        await Assert.ThrowsAsync<HttpRequestException>(() => Http.GetAsync(address, Cancel));
        await ChangeAsync(device, "normal");
        Assert.Equal(status, (await Http.GetAsync(address, Cancel)).StatusCode);
    }

    [Theory]
    [InlineData("normal", "Idle", "ScannerAdfLoaded")]
    [InlineData("tray-empty", "Idle", "ScannerAdfEmpty")]
    [InlineData("jam", "Stopped", "ScannerAdfJam")]
    [InlineData("busy", "Processing", "ScannerAdfLoaded")]
    public async Task The_scanner_reports_the_scenario(string scenario, string state, string feeder)
    {
        await ChangeAsync("scanner", scenario);
        Assert.Equal((state, feeder, null), await new ScanClient(Http, Simulator.Scanner.Address).StatusAsync());
    }

    [Fact]
    public async Task The_control_server_changes_the_scenarios()
    {
        Assert.Equal(HttpStatusCode.OK, (await ControlAsync("scenario/hp/jam")).StatusCode);
        Assert.Equal(Scenario.Jam, Simulator.Hp.Scenario);
        Assert.Equal(HttpStatusCode.OK, (await ControlAsync("scenario/printer/offline")).StatusCode);
        using var state = JsonDocument.Parse(await Http.GetStringAsync(new Uri(Simulator.Control.Address, "state"), Cancel));
        var printer = state.RootElement.GetProperty("devices").GetProperty("printer");
        Assert.Equal(("offline", false, Simulator.Printer.Port),
            (printer.GetProperty("scenario").GetString(), printer.GetProperty("online").GetBoolean(), printer.GetProperty("port").GetInt32()));

        Assert.False(Simulator.Control.StopRequested.IsCompleted);
        await ControlAsync("stop");
        Assert.True(Simulator.Control.StopRequested.IsCompleted);
    }

    [Theory]
    [InlineData("scenario/scanner/ink-low", HttpStatusCode.BadRequest)]
    [InlineData("scenario/hp/unknown", HttpStatusCode.BadRequest)]
    [InlineData("scenario/nobody/normal", HttpStatusCode.NotFound)]
    [InlineData("anything", HttpStatusCode.NotFound)]
    public async Task The_control_server_refuses_nonsense(string path, HttpStatusCode status) =>
        Assert.Equal(status, (await ControlAsync(path)).StatusCode);

    [Fact]
    public async Task A_device_can_start_with_a_scenario()
    {
        var options = SimulatorOptions.Parse(["--scenario", "hp=ink-low", "--scenario", "scanner=offline"]);
        using var simulator = new Simulator(SimulatorPorts.Free, Fast);
        await simulator.StartAsync(options.Scenarios);
        Assert.Equal([Scenario.Normal, Scenario.InkLow, Scenario.Offline], simulator.Devices.Select(d => d.Scenario));
        Assert.Equal([true, true, false], simulator.Devices.Select(d => d.IsOnline));
        Assert.NotEqual(0, simulator.Scanner.Port);
    }

    [Theory]
    [InlineData("--scenario", "hp=unknown")]
    [InlineData("--scenario", "nobody=normal")]
    [InlineData("--hp-port", "70000")]
    [InlineData("--duration", "-1")]
    [InlineData("--unknown", "1")]
    [InlineData("--output")]
    public void A_wrong_command_line_is_refused(params string[] arguments) =>
        Assert.Throws<ArgumentException>(() => SimulatorOptions.Parse(arguments));
}
