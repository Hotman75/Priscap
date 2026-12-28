using System.Net;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>A web page open on this machine must not drive the simulator.</summary>
public sealed class ControlAccessTests : SimulatorTest
{
    private async Task<HttpStatusCode> SendAsync(HttpMethod method, string path, string? host = null, string? origin = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(Simulator.Control.Address, path));
        if (host is not null) request.Headers.Host = host.Replace("PORT", $"{Simulator.Control.Port}", StringComparison.Ordinal);
        if (origin is not null) request.Headers.Add("Origin", origin);
        return (await Http.SendAsync(request, Cancel)).StatusCode;
    }

    [Theory]
    [InlineData(null, "http://example.com")]
    [InlineData(null, "null")]
    [InlineData(null, "http://127.0.0.1")]
    [InlineData("example.com", null)]
    [InlineData("example.com:PORT", null)]
    [InlineData("127.0.0.1.example.com:PORT", null)]
    [InlineData("127.0.0.1:1", null)]
    public async Task A_web_page_is_refused(string? host, string? origin)
    {
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(HttpMethod.Post, "scenario/hp/jam", host, origin));
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(HttpMethod.Post, "stop", host, origin));
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(HttpMethod.Get, "state", host, origin));
        Assert.Equal(Scenario.Normal, Simulator.Hp.Scenario);
        Assert.False(Simulator.Control.StopRequested.IsCompleted);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("127.0.0.1:PORT")]
    [InlineData("localhost:PORT")]
    public async Task A_program_of_this_machine_is_accepted(string? host)
    {
        Assert.Equal(HttpStatusCode.OK, await SendAsync(HttpMethod.Post, "scenario/hp/jam", host));
        Assert.Equal(Scenario.Jam, Simulator.Hp.Scenario);
    }
}
