using System.Net;
using System.Text;
using PrinterApp.PrinterSim.Scenarios;
using PrinterApp.Tests;

namespace PrinterApp.PrinterSim.Tests;

public class InkConfirmationTests : SimulatorTest
{
    private const string Path = "DevMgmt/ConsumableConfigDyn.xml";

    [Fact]
    public async Task Only_the_recorded_form_makes_the_printer_go_on()
    {
        var hp = Simulator.Devices.Single(d => d.Name == "hp");
        await hp.ChangeAsync(Scenario.InkLow);
        using var client = new HttpClient { BaseAddress = hp.Address };
        var form = await File.ReadAllBytesAsync(System.IO.Path.Combine(SourceTree.Root, "tests/Fixtures/hp-officejet-5740/ledm/ConsumableConfigDyn.acknowledge-request.xml"), Cancel);
        var whole = await client.GetByteArrayAsync(new Uri(Path, UriKind.Relative), Cancel);

        foreach (var wrong in new[] { whole, Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(form).Replace("CMY", "K", StringComparison.Ordinal)) })
        {
            Assert.Equal(HttpStatusCode.MethodNotAllowed, await PutAsync(client, wrong));
            Assert.Equal(Scenario.InkLow, hp.Scenario);
        }
        Assert.Equal(HttpStatusCode.OK, await PutAsync(client, form));
        Assert.Equal(Scenario.InkConfirmed, hp.Scenario);
        Assert.Contains("newGenuineHP", await client.GetStringAsync(new Uri(Path, UriKind.Relative), Cancel), StringComparison.Ordinal);
    }

    private static async Task<HttpStatusCode> PutAsync(HttpClient client, byte[] body)
    {
        using var content = new ByteArrayContent(body);
        using var answer = await client.PutAsync(new Uri(Path, UriKind.Relative), content, Cancel);
        return answer.StatusCode;
    }
}
