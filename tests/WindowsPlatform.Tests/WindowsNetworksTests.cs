using System.Runtime.Versioning;
using PrinterApp.WindowsPlatform.Network;

namespace PrinterApp.WindowsPlatform.Tests;

[SupportedOSPlatform("windows")]
public sealed class WindowsNetworksTests
{
    [Fact]
    public void The_network_of_this_computer_can_be_read()
    {
        var network = new WindowsNetworks().Find("test");
        Assert.SkipWhen(network is null, "This computer is on no network.");
        Assert.False(string.IsNullOrWhiteSpace(network.Name));
        Assert.True(network.Holds(network.Address, network.Address));
        if (network.IsPublic) Assert.Empty(network.Doors);
        TestContext.Current.SendDiagnosticMessage("{0} public={1} /{2} doors={3}", network.Name.Length, network.IsPublic, network.PrefixLength, string.Join(' ', network.Doors));
    }

    [Theory]
    // Private, discovery and DIAL allowed.
    [InlineData(1, true, false, true, true, "5357 10247")]
    [InlineData(1, true, false, false, true, "10247")]
    [InlineData(1, true, false, false, false, "")]
    // Everything blocked, whatever the rules say.
    [InlineData(1, true, true, true, true, "")]
    // No firewall.
    [InlineData(1, false, true, false, false, "5357 10247")]
    [InlineData(2, true, false, false, true, "10247")]
    public void Only_the_doors_that_the_firewall_leaves_open_are_used(int kind, bool isOn, bool blocksAll, bool discovery, bool dial, string expected)
    {
        var doors = FirewallDoors.For((NetworkKind)kind, "app", (name, arguments) =>
        {
            Assert.Equal(kind == 2 ? 1 : 2, arguments[0]);
            return name switch
            {
                "FirewallEnabled" => isOn,
                "BlockAllInboundTraffic" => blocksAll,
                "IsRuleGroupEnabled" => ((string)arguments[1]).EndsWith("32752", StringComparison.Ordinal) ? discovery : dial,
                _ => throw new InvalidOperationException(name),
            };
        });
        Assert.Equal(expected, string.Join(' ', doors.Select(d => d.Port)));
        Assert.All(doors, d => Assert.Equal(d.Port == 5357 ? ("*", "/app/") : ("+", "/apps/app/"), (d.Host, d.Folder)));
    }

    [Fact]
    public void A_public_network_has_no_door() => Assert.Empty(FirewallDoors.For(NetworkKind.Public, "app"));
}
