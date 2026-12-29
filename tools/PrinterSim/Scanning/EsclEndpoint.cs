using PrinterApp.PrinterSim.Http;
using PrinterApp.PrinterSim.Models;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Scanning;

/// <summary>The eSCL protocol (Mopria): capabilities, status, and scans page after page.</summary>
internal sealed class EsclEndpoint(ScannerModel model, ScanQueue queue, Func<Scenario> scenario, Func<Uri> address)
{
    public const string Root = "/eSCL", Jobs = $"{Root}/ScanJobs";
    private const string Xml = "text/xml";

    private readonly IReadOnlyDictionary<string, ScanSource> _sources = ScanSource.ReadAll(model.Capabilities);

    /// <returns>Null if the path is not part of eSCL.</returns>
    public async Task<HttpResponse?> AnswerAsync(HttpRequest request, CancellationToken cancel)
    {
        if (!request.Path.StartsWith($"{Root}/", StringComparison.Ordinal)) return null;
        return request.Path[(Root.Length + 1)..].Split('/') switch
        {
            ["ScannerCapabilities"] => Read(request, () => model.Capabilities),
            ["ScannerStatus"] => Read(request, Status),
            ["ScanJobs"] => request.Method == "POST" ? Create(request.Body) : HttpResponse.MethodNotAllowed("POST"),
            ["ScanJobs", var id] when queue.Find(id) is not null =>
                request.Method == "DELETE" ? Cancel(id) : HttpResponse.MethodNotAllowed("DELETE"),
            ["ScanJobs", var id, "NextDocument"] when queue.Find(id) is not null =>
                request.Method == "GET" ? await NextPageAsync(id, cancel) : HttpResponse.MethodNotAllowed("GET"),
            _ => HttpResponse.Text(404, "Not found."),
        };
    }

    private static HttpResponse Read(HttpRequest request, Func<ReadOnlyMemory<byte>> content) =>
        request.IsRead ? HttpResponse.Content(Xml, content()) : HttpResponse.MethodNotAllowed("GET, HEAD");

    private ReadOnlyMemory<byte> Status()
    {
        var jobs = queue.Jobs;
        if (jobs.Count == 0 && model.RecordedStatus(scenario()) is { } recorded) return recorded;
        var (state, feeder) = model.State(scenario());
        if (jobs.Any(j => j.State == ScanJobState.Processing)) state = "Processing";
        return ScannerStatus.Write(model.Version, state, feeder, jobs);
    }

    private HttpResponse Create(ReadOnlyMemory<byte> body)
    {
        ScanSettings settings;
        try
        {
            settings = ScanSettings.Read(body, _sources);
        }
        catch (InvalidXmlException ex)
        {
            return HttpResponse.Text(400, ex.Message);
        }
        catch (RefusedSettingsException ex)
        {
            return HttpResponse.Text(409, ex.Message);
        }
        var (state, feeder) = model.State(scenario());
        if (state != "Idle") return TryAgain("The scanner is not available.", seconds: 5);
        var fromFeeder = settings.Source == ScanSource.Feeder;
        if (fromFeeder && feeder != "ScannerAdfLoaded") return HttpResponse.Text(409, $"Feeder: {feeder}.");
        if (queue.Create(settings, !fromFeeder ? 1 : scenario() == Scenario.FeederMisfeed ? 0 : model.FeederPages) is not { } job) return TryAgain("Another scan is running.", seconds: 5);
        var path = $"{Jobs}/{job.Id}";
        return new(201) { Headers = [("Location", model.GivesAbsoluteLocation ? new Uri(address(), path).ToString() : path)] };
    }

    private async Task<HttpResponse> NextPageAsync(string id, CancellationToken cancel)
    {
        var (job, isReady) = await queue.CheckAsync(id, model.WaitsUntilReady, cancel);
        if (job.State is ScanJobState.Canceled or ScanJobState.Aborted) return HttpResponse.Text(410, "The scan was cancelled.");
        if (job.State == ScanJobState.Processing && job.Settings.Source == ScanSource.Feeder && model.State(scenario()).Feeder is not "ScannerAdfLoaded" and var feeder)
        {
            queue.Abort(id);
            return HttpResponse.Text(409, $"Feeder: {feeder}.");
        }
        if (job.State == ScanJobState.Processing && !isReady) return TryAgain("The page is not ready.", seconds: 1);
        if (queue.TakePage(id) is not { } number) return HttpResponse.Text(404, "No page left.");
        var (format, data) = ScannedPage.Render(job.Settings, number);
        return HttpResponse.Content(format, data) with { Headers = [("Content-Location", $"{Jobs}/{id}/{number}")] };
    }

    private HttpResponse Cancel(string id) => queue.Cancel(id) ? new(200) : HttpResponse.Text(404, "The scan is already finished.");

    private static HttpResponse TryAgain(string message, int seconds) => HttpResponse.Text(503, message, ("Retry-After", $"{seconds}"));
}
