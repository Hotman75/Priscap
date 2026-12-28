using PrinterApp.Ipp.Client;

namespace PrinterApp.Ipp.Tests;

public class IppUriTests
{
    [Theory]
    [InlineData("ipp://printer.local/ipp/print", "http://printer.local:631/ipp/print", "printer.local")]
    [InlineData("ipps://user:secret@10.0.0.1:8443/", "https://10.0.0.1:8443/", "10.0.0.1")]
    [InlineData("ipp://[fe80::1%12]/ipp", "http://[fe80::1]:631/ipp", "fe80::1%12")]
    public void Http_goes_to_the_same_host_and_keeps_its_zone(string printer, string http, string host)
    {
        var address = IppUri.ToHttp(new(printer));
        Assert.Equal((http, host), (address.AbsoluteUri, address.IdnHost));
    }
}
