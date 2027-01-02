using System.Net;
using System.Text;
using PrinterApp.Tests;

namespace PrinterApp.PrinterSim.Tests;

public class LanguageTests : SimulatorTest
{
    private static readonly Uri Page = new("DevMgmt/ProductConfigDyn.xml", UriKind.Relative);

    [Fact]
    public async Task Only_the_recorded_form_with_a_language_it_has_is_taken()
    {
        using var client = new HttpClient { BaseAddress = Simulator.Devices.Single(d => d.Name == "hp").Address };
        var form = await File.ReadAllTextAsync(Path.Combine(SourceTree.Root, "tests/Fixtures/hp-officejet-5740/ledm/ProductConfigDyn.language-request.xml"), Cancel);
        var before = await client.GetStringAsync(Page, Cancel);

        foreach (var wrong in new[] { before, To("xx"), form.Replace("</prdcfgdyn:ProductLanguage>", "<dd:CountryAndRegionName>france</dd:CountryAndRegionName></prdcfgdyn:ProductLanguage>", StringComparison.Ordinal) })
        {
            Assert.NotEqual(HttpStatusCode.OK, await PutAsync(client, wrong));
            Assert.Equal(before, await client.GetStringAsync(Page, Cancel));
        }
        Assert.Equal(HttpStatusCode.OK, await PutAsync(client, To("fr")));
        // As the real one did: both at once, and nothing else.
        Assert.Equal(
            before.Replace(">en</dd:DeviceLanguage>", ">fr</dd:DeviceLanguage>", StringComparison.Ordinal).Replace(">en</dd:PreferredLanguage>", ">fr</dd:PreferredLanguage>", StringComparison.Ordinal),
            await client.GetStringAsync(Page, Cancel));
        Assert.Equal(HttpStatusCode.OK, await PutAsync(client, form));
        Assert.Equal(before, await client.GetStringAsync(Page, Cancel));

        string To(string language) => form.Replace(">en<", $">{language}<", StringComparison.Ordinal);
    }

    private static async Task<HttpStatusCode> PutAsync(HttpClient client, string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "text/xml");
        using var answer = await client.PutAsync(Page, content, Cancel);
        return answer.StatusCode;
    }
}
