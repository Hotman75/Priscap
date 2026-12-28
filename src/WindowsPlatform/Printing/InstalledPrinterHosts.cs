using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;

namespace PrinterApp.WindowsPlatform.Printing;

/// <summary>Lists the addresses of the printers added to Windows. Only reads, and any user may do it.</summary>
[SupportedOSPlatform("windows")]
public static class InstalledPrinterHosts
{
    private const string Printers = @"SYSTEM\CurrentControlSet\Control\Print\Printers";
    private const string TcpPorts = @"SYSTEM\CurrentControlSet\Control\Print\Monitors\Standard TCP/IP Port\Ports";

    /// <returns>Nothing when Windows does not let them be read.</returns>
    public static IReadOnlyList<string> Read()
    {
        try
        {
            using var printers = Registry.LocalMachine.OpenSubKey(Printers);
            using var tcpPorts = Registry.LocalMachine.OpenSubKey(TcpPorts);
            return printers is null ? [] : [.. printers.GetSubKeyNames().SelectMany(name => PortsOf(printers, name)).Distinct().SelectMany(port => HostsOf(tcpPorts, port))];
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return [];
        }
    }

    /// <summary>A printer may share its work between several ports.</summary>
    private static string[] PortsOf(RegistryKey printers, string name)
    {
        using var printer = printers.OpenSubKey(name);
        return (printer?.GetValue("Port") as string ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static IReadOnlyList<string> HostsOf(RegistryKey? tcpPorts, string port)
    {
        using var known = tcpPorts?.OpenSubKey(port);
        return PortHost.Of(port, known?.GetValue("HostName") as string, known?.GetValue("IPAddress") as string);
    }
}
