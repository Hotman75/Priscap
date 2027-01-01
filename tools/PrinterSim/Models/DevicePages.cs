using System.Text;
using PrinterApp.PrinterSim.Http;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Models;

/// <summary>The pages a printer makes itself, with what the real ones have: a link that leaves, a file, a setting.</summary>
internal static class DevicePages
{
    private const string Home = """
        <!doctype html><html lang="en"><title>Simulated printer</title>
        <h1>Simulated printer</h1>
        <p><a href="/sleep">Sleep</a></p>
        <p><a href="https://maker.example/support">Support on the site of the maker</a></p>
        <p><a href="https://maker.example/news" target="_blank">News in another window</a></p>
        <p><a href="/report.csv">Report</a></p>
        """;

    private const string Sleep = """
        <!doctype html><html lang="en"><title>Sleep</title>
        <h1>Sleep</h1>
        <p><label>After <input value="10"> minutes</label></p>
        <p><a href="/">Home</a></p>
        """;

    /// <param name="secure">Where the same pages are, encrypted; null when they are not.</param>
    /// <returns>Null if the path is not one of these pages.</returns>
    public static HttpResponse? Answer(HttpRequest request, Scenario scenario, int port, Uri? secure)
    {
        if (request.Path != "/") return Answer(request);
        if (scenario == Scenario.PagePassword && !request.Headers.ContainsKey("Authorization"))
            return HttpResponse.Text(401, "Password required.", ("WWW-Authenticate", "Basic realm=\"Simulated printer\""));
        if (scenario == Scenario.PageRenamed) return To($"http://renamed-printer.example:{port}/sleep");
        return scenario == Scenario.PageSecure && secure is not null ? To(secure.AbsoluteUri) : Answer(request);
    }

    /// <returns>Null if the path is not one of these pages.</returns>
    public static HttpResponse? Answer(HttpRequest request)
    {
        var response = request.Path switch
        {
            "/" => Page(Home),
            "/sleep" => Page(Sleep),
            "/report.csv" => HttpResponse.Content("text/csv", "pages,12"u8.ToArray()) with { Headers = [("Content-Disposition", "attachment; filename=report.csv")] },
            _ => null,
        };
        return response is null || request.IsRead ? response : HttpResponse.MethodNotAllowed("GET, HEAD");
    }

    private static HttpResponse To(string address) => HttpResponse.Text(302, "", ("Location", address));

    private static HttpResponse Page(string html) => HttpResponse.Content("text/html; charset=utf-8", Encoding.UTF8.GetBytes(html));
}
