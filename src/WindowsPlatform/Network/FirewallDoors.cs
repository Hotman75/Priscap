using System.Reflection;
using System.Runtime.Versioning;
using PrinterApp.Phone;

namespace PrinterApp.WindowsPlatform.Network;

/// <summary>
/// The two addresses that Windows shares between programs, and that its own firewall rules leave open to the
/// local network. Listening anywhere else would ask the user to change the firewall, as an administrator.
/// The state of the firewall is only read here.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class FirewallDoors
{
    /// <summary>"Network discovery": reserved for the devices and the web services of the local network.</summary>
    private const string DiscoveryRules = "@FirewallAPI.dll,-32752";

    /// <summary>"DIAL protocol server": reserved for the apps that answer a phone or a television.</summary>
    private const string DialRules = "@FirewallAPI.dll,-37101";

    private const int Domain = 1;
    private const int Private = 2;

    /// <returns>The best first. None on a public network, where Windows keeps other devices out.</returns>
    public static IReadOnlyList<PhoneDoor> For(NetworkKind network, string folder) =>
        network == NetworkKind.Public ? [] : For(network, folder, Ask());

    /// <param name="ask">Reads a property of the firewall, by its name, for a profile and maybe a group of rules.</param>
    internal static IReadOnlyList<PhoneDoor> For(NetworkKind network, string folder, Func<string, object[], bool> ask)
    {
        var profile = network == NetworkKind.Domain ? Domain : Private;
        var isOpen = !ask("FirewallEnabled", [profile]);
        if (!isOpen && ask("BlockAllInboundTraffic", [profile])) return [];
        var doors = new List<PhoneDoor>();
        if (isOpen || ask("IsRuleGroupEnabled", [profile, DiscoveryRules])) doors.Add(new("*", 5357, $"/{folder}/"));
        if (isOpen || ask("IsRuleGroupEnabled", [profile, DialRules])) doors.Add(new("+", 10247, $"/apps/{folder}/"));
        return doors;
    }

    private static Func<string, object[], bool> Ask()
    {
        var type = Type.GetTypeFromProgID("HNetCfg.FwPolicy2", throwOnError: true)!;
        var firewall = Activator.CreateInstance(type)!;
        return (name, arguments) => (bool)type.InvokeMember(name, BindingFlags.GetProperty | BindingFlags.InvokeMethod, null, firewall, arguments, null)!;
    }
}
