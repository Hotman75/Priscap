using System.Net;

namespace PrinterApp.Phone.Tests;

public sealed class LocalNetworkTests
{
    [Theory]
    [InlineData("192.0.2.10", 24, "192.0.2.77", "192.0.2.10", true)]
    [InlineData("192.0.2.10", 24, "::ffff:192.0.2.77", "::ffff:192.0.2.10", true)]
    [InlineData("192.0.2.10", 24, "198.51.100.7", "192.0.2.10", false)]
    [InlineData("192.0.2.10", 24, "192.0.2.77", "198.51.100.1", false)]
    [InlineData("192.0.2.10", 28, "192.0.2.77", "192.0.2.10", false)]
    [InlineData("10.20.30.40", 13, "10.23.1.1", "10.20.30.40", true)]
    [InlineData("10.20.30.40", 13, "10.24.1.1", "10.20.30.40", false)]
    public void Only_a_phone_of_the_same_network_is_answered(string own, int prefix, string phone, string asked, bool expected)
    {
        var network = new LocalNetwork("Home", false, IPAddress.Parse(own), prefix, []);
        Assert.Equal(expected, network.Holds(IPAddress.Parse(phone), IPAddress.Parse(asked)));
    }
}
