using System.Net.Sockets;
using System.Text.Json;
using PrinterApp.PrinterSim.Http;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Control;

/// <summary>
/// Changes the scenarios from outside. It has its own port, to answer even when a device is offline.
/// It is for programs of this machine: what comes from a web page is refused.
/// </summary>
public sealed class ControlServer : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly IReadOnlyList<SimulatedDevice> _devices;
    private readonly LoopbackServer _server;
    private readonly TaskCompletionSource _stop = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal ControlServer(int port, IReadOnlyList<SimulatedDevice> devices)
    {
        _devices = devices;
        _server = new(port, AnswerAsync);
    }

    public int Port => _server.Port;

    public Uri Address => _server.BaseAddress;

    /// <summary>Ends when someone asks the simulator to stop.</summary>
    public Task StopRequested => _stop.Task;

    internal void Start() => _server.Start();

    public void Dispose() => _server.Dispose();

    private async Task<HttpResponse> AnswerAsync(HttpRequest request, CancellationToken cancel)
    {
        if (!IsLocal(request)) return Failure(403, "Requests of web pages and other host names are refused.");
        switch (request.Method, request.Path.Trim('/').Split('/'))
        {
            case ("GET", ["state"]):
                return Write(200, new
                {
                    devices = _devices.ToDictionary(d => d.Name, Summary),
                    scenarios = Scenario.All.ToDictionary(s => s.Name, s => s.Description),
                });
            case ("POST", ["stop"]):
                _stop.TrySetResult();
                return Write(200, new { stopping = true });
            case ("POST", ["scenario", var name, var scenario]):
                return _devices.FirstOrDefault(d => d.Name == name) is { } device
                    ? await ChangeAsync(device, scenario)
                    : Failure(404, "There is no such device.");
            default:
                return Failure(404, "GET /state, POST /scenario/<device>/<scenario>, POST /stop");
        }
    }

    /// <summary>
    /// A browser sends an origin with what a page posts; a page that made its own name lead to this
    /// machine is betrayed by that name.
    /// </summary>
    private bool IsLocal(HttpRequest request) =>
        !request.Headers.ContainsKey("Origin")
        && (request.Header("Host") == Address.Authority
            || request.Header("Host").Equals(new UriBuilder(Address) { Host = "localhost" }.Uri.Authority, StringComparison.OrdinalIgnoreCase));

    private static async Task<HttpResponse> ChangeAsync(SimulatedDevice device, string name)
    {
        if (Scenario.Find(name) is not { } scenario || !device.Supports(scenario)) return Failure(400, "This cannot happen to this device.");
        try
        {
            await device.ChangeAsync(scenario);
        }
        catch (SocketException ex)
        {
            return Failure(500, $"The port could not be opened again: {ex.Message}");
        }
        return Write(200, Summary(device));
    }

    private static object Summary(SimulatedDevice device) =>
        new { port = device.Port, scenario = device.Scenario.Name, online = device.IsOnline };

    private static HttpResponse Failure(int status, string error) => Write(status, new { error });

    private static HttpResponse Write(int status, object value) =>
        HttpResponse.Content("application/json; charset=utf-8", JsonSerializer.SerializeToUtf8Bytes(value, Json)) with { Status = status };
}
