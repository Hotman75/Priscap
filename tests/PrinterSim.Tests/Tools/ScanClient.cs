using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>What to ask from a scanner. Texts, so that a test can ask for nonsense.</summary>
internal sealed record ScanRequest
{
    public string X { get; init; } = "0";
    public string Y { get; init; } = "0";
    public string Width { get; init; } = "2550";
    public string Height { get; init; } = "3508";
    public string Source { get; init; } = "Platen";
    public string Mode { get; init; } = "RGB24";
    public string Resolution { get; init; } = "300";
    public string Format { get; init; } = "image/png";

    public byte[] ToXml() => Encoding.UTF8.GetBytes($"""
        <?xml version="1.0" encoding="UTF-8"?>
        <scan:ScanSettings xmlns:scan="http://schemas.hp.com/imaging/escl/2011/05/03" xmlns:pwg="http://www.pwg.org/schemas/2010/12/sm">
          <pwg:Version>2.5</pwg:Version>
          <pwg:ScanRegions><pwg:ScanRegion>
            <pwg:ContentRegionUnits>escl:ThreeHundredthsOfInches</pwg:ContentRegionUnits>
            <pwg:XOffset>{X}</pwg:XOffset><pwg:YOffset>{Y}</pwg:YOffset><pwg:Width>{Width}</pwg:Width><pwg:Height>{Height}</pwg:Height>
          </pwg:ScanRegion></pwg:ScanRegions>
          <pwg:InputSource>{Source}</pwg:InputSource>
          <scan:ColorMode>{Mode}</scan:ColorMode>
          <scan:XResolution>{Resolution}</scan:XResolution><scan:YResolution>{Resolution}</scan:YResolution>
          <pwg:DocumentFormat>{Format}</pwg:DocumentFormat>
        </scan:ScanSettings>
        """);
}

internal sealed class ScanClient(HttpClient http, Uri device)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async Task<HttpResponseMessage> PostAsync(byte[] settings)
    {
        using var content = new ByteArrayContent(settings);
        content.Headers.ContentType = new MediaTypeHeaderValue("text/xml");
        return await http.PostAsync(new Uri(device, "eSCL/ScanJobs"), content, Cancel);
    }

    /// <returns>The address of the scan, which must be accepted.</returns>
    public async Task<Uri> StartAsync(byte[] settings)
    {
        using var response = await PostAsync(settings);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return new Uri(device, response.Headers.Location!);
    }

    /// <summary>The next page; tries again on "503", as a real client.</summary>
    public async Task<(HttpStatusCode Status, string? Type, byte[] Data)> NextAsync(Uri scan)
    {
        for (var i = 0; i < 1000; i++)
        {
            using var response = await http.GetAsync(new Uri($"{scan}/NextDocument"), Cancel);
            if (response.StatusCode != HttpStatusCode.ServiceUnavailable)
                return (response.StatusCode, response.Content.Headers.ContentType?.MediaType, await response.Content.ReadAsByteArrayAsync(Cancel));
            await Task.Delay(10, Cancel);
        }
        throw new TimeoutException("The page was never ready.");
    }

    /// <summary>A small gray page.</summary>
    public async Task<byte[]> ScanJpegAsync()
    {
        var scan = await StartAsync(new ScanRequest { Format = "image/jpeg", Mode = "Grayscale8", Resolution = "75" }.ToXml());
        return (await NextAsync(scan)).Data;
    }

    /// <summary>State, AdfState and, if there are scans, the JobState of the newest.</summary>
    public async Task<(string State, string Feeder, string? Job)> StatusAsync()
    {
        var root = XElement.Parse(await http.GetStringAsync(new Uri(device, "eSCL/ScannerStatus"), Cancel));
        return (First("State")!, First("AdfState")!, First("JobState"));

        string? First(string name) => root.Descendants().FirstOrDefault(e => e.Name.LocalName == name)?.Value;
    }
}
