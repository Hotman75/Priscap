using System.Net;
using PrinterApp.Discovery.Scan;

namespace PrinterApp.Discovery.Tests;

public class ScanRangeTests
{
    [Theory]
    [InlineData("192.168.1.0/24", 254, "192.168.1.1", "192.168.1.254")]
    [InlineData("192.168.1.77/24", 254, "192.168.1.1", "192.168.1.254")]
    [InlineData("10.0.0.0/22", 1022, "10.0.0.1", "10.0.3.254")]
    [InlineData(" 172.16.5.10 - 172.16.5.12 ", 3, "172.16.5.10", "172.16.5.12")]
    [InlineData("192.168.1.20", 1, "192.168.1.20", "192.168.1.20")]
    [InlineData("192.168.1.20/32", 1, "192.168.1.20", "192.168.1.20")]
    [InlineData("192.168.1.20/31", 2, "192.168.1.20", "192.168.1.21")]
    public void Reads_private_ranges(string text, int count, string first, string last)
    {
        var range = ScanRange.TryParse(text)!;
        Assert.Equal(count, range.Count);
        Assert.Equal((first, last), (range.Addresses.First().ToString(), range.Addresses.Last().ToString()));
    }

    [Theory]
    [InlineData("8.8.8.0/24")]
    [InlineData("172.32.0.0/24")]
    [InlineData("100.64.0.0/24")]
    [InlineData("127.0.0.1")]
    [InlineData("10.0.0.0/8")]
    [InlineData("10.0.0.0/21")]
    [InlineData("0.0.0.0/0")]
    [InlineData("192.168.255.250-192.169.0.5")]
    [InlineData("192.168.1.50-192.168.1.10")]
    [InlineData("192.168.1.0/33")]
    [InlineData("10")]
    [InlineData("192.168.010.1")]
    [InlineData("192.168.1.00")]
    [InlineData("192.168.1.0x10")]
    [InlineData("192.168.1.0/024")]
    [InlineData("192.168.1.0/+24")]
    [InlineData("192.168.1. 1")]
    [InlineData("1-2-3")]
    [InlineData("fe80::/64")]
    [InlineData("printer.local")]
    [InlineData("")]
    public void Refuses_public_too_large_or_unreadable_ranges(string text) => Assert.Null(ScanRange.TryParse(text));

    [Fact]
    public void Local_ranges_are_the_256_neighbours_of_each_private_address()
    {
        var ranges = ScanRange.Around(new[] { "10.20.30.40", "10.20.30.41", "81.2.3.4", "::1", "192.168.0.9" }.Select(IPAddress.Parse));
        Assert.Equal(["10.20.30.1", "192.168.0.1"], ranges.Select(r => r.Addresses.First().ToString()));
        Assert.All(ranges, r => Assert.Equal(254, r.Count));
    }

    [Fact]
    public void Options_cannot_exceed_the_limits()
    {
        var options = new ScanOptions { Rate = 100_000, ParallelHosts = 0 };
        Assert.Equal((ScanOptions.MaximumRate, 1), (options.Rate, options.ParallelHosts));
    }
}
