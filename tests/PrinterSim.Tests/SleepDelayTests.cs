using System.Net;
using System.Text;
using PrinterApp.Tests;

namespace PrinterApp.PrinterSim.Tests;

public class SleepDelayTests : SimulatorTest
{
    private static readonly Uri Page = new("DevMgmt/ProductConfigDyn.xml", UriKind.Relative);

    [Fact]
    public async Task Only_the_recorded_form_with_an_allowed_delay_is_taken()
    {
        using var client = new HttpClient { BaseAddress = Simulator.Devices.Single(d => d.Name == "hp").Address };
        var form = await File.ReadAllTextAsync(Path.Combine(SourceTree.Root, "tests/Fixtures/hp-officejet-5740/ledm/ProductConfigDyn.sleep-request.xml"), Cancel);
        var before = await client.GetStringAsync(Page, Cancel);
        Assert.Contains(">5minutes<", before, StringComparison.Ordinal);

        foreach (var wrong in new[] { before, form.Replace("10minutes", "30minutes", StringComparison.Ordinal) })
        {
            Assert.NotEqual(HttpStatusCode.OK, await PutAsync(client, wrong));
            Assert.Equal(before, await client.GetStringAsync(Page, Cancel));
        }
        Assert.Equal(HttpStatusCode.OK, await PutAsync(client, form));
        Assert.Equal(before.Replace(">5minutes<", ">10minutes<", StringComparison.Ordinal), await client.GetStringAsync(Page, Cancel));
    }

    private static async Task<HttpStatusCode> PutAsync(HttpClient client, string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "text/xml");
        using var answer = await client.PutAsync(Page, content, Cancel);
        return answer.StatusCode;
    }
}
