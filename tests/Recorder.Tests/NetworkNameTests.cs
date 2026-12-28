using System.Text;
using PrinterApp.Recorder.Reading;

namespace PrinterApp.Recorder.Tests;

/// <summary>The name of the Wi-Fi network, which some printers only write in hexadecimal.</summary>
public sealed class NetworkNameTests
{
    [Theory]
    [InlineData("Zoe-Net-42", false, true)]
    [InlineData("Zoe-Net-42", true, true)]
    [InlineData("Café-Zoé", false, true)]
    [InlineData("Café-Zoé", true, true)]
    [InlineData("Zoe-Net-42", false, false)]
    [InlineData("Zoe-Net-42", true, false)]
    [InlineData("Café-Zoé", false, false)]
    [InlineData("Café-Zoé", true, false)]
    public void A_name_only_given_in_hexadecimal_is_replaced(string name, bool isUpper, bool isFirstChild)
    {
        var bytes = Encoding.UTF8.GetBytes(name);
        var hexadecimal = isUpper ? Convert.ToHexString(bytes) : Convert.ToHexStringLower(bytes);
        var before = isFirstChild ? "" : "<wifi:Channel>6</wifi:Channel>";
        var page = $"""
            <io:Adapters xmlns:io="urn:io" xmlns:wifi="urn:wifi">
              <dd:Name xmlns:dd="urn:dd">Wifi0</dd:Name>
              <io:WifiNetwork>{before}
                <wifi:SSID>{hexadecimal}</wifi:SSID>
              </io:WifiNetwork>
              <io:WifiProfile>{before}
                <wifi:SSID>{hexadecimal}</wifi:SSID>
              </io:WifiProfile>
            </io:Adapters>
            """;
        var answer = new Answer("GET", 80, "/IoMgmt/Adapters", 200, new Dictionary<string, string>(), Encoding.UTF8.GetBytes(page), null);
        var written = Encoding.UTF8.GetString(Recording.Create([answer]).Files["IoMgmt-Adapters.xml"]);
        Assert.DoesNotContain(hexadecimal, written, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(page.Length, written.Length);
    }
}
