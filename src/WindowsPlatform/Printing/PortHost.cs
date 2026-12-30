namespace PrinterApp.WindowsPlatform.Printing;

/// <summary>Finds the device behind a printer port of Windows.</summary>
public static class PortHost
{
    /// <param name="port">The name of the port: free text, or the address itself for an Internet printer.</param>
    /// <param name="hostName">What a standard TCP/IP port says, a name or an IP address.</param>
    /// <param name="address">The last address a standard TCP/IP port used.</param>
    /// <returns>
    /// Every address worth asking: a name may no longer be known where the last address still answers, and an
    /// Internet printer may share its device with a scanner on the usual ports. Empty for USB, file, WSD.
    /// </returns>
    public static IReadOnlyList<string> Of(string port, string? hostName, string? address)
    {
        var known = new[] { hostName, address }.Where(text => !string.IsNullOrWhiteSpace(text)).Select(text => text!.Trim()).Distinct().ToArray();
        if (known.Length > 0) return known;
        if (!Uri.TryCreate(port, UriKind.Absolute, out var uri) || uri.Host.Length == 0) return [];
        if (uri.Scheme is not ("http" or "https" or "ipp" or "ipps")) return [];
        var exact = new UriBuilder(uri.Scheme is "https" or "ipps" ? "ipps" : "ipp", uri.Host, uri.Port, uri.AbsolutePath);
        return [exact.Uri.AbsoluteUri, uri.Host];
    }

    /// <returns>The one place where the port sends its documents now. Null when it does not tell.</returns>
    public static string? TargetOf(string port, string? hostName, string? address)
    {
        // An internet port gives its whole address first, then its host.
        var hosts = Of(port, hostName, address).ToList();
        return hosts.Find(host => !host.Contains("://", StringComparison.Ordinal));
    }
}
