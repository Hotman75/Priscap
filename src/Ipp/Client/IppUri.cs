namespace PrinterApp.Ipp.Client;

/// <summary>Addresses of printers: "ipp" is HTTP and "ipps" is HTTPS, both on port 631 unless told otherwise.</summary>
public static class IppUri
{
    public const int DefaultPort = 631;

    public static bool IsValid(Uri uri) => uri.IsAbsoluteUri && uri.Scheme is "ipp" or "ipps" && uri.Host.Length > 0;

    /// <summary>The address used on the network, without any user name or password.</summary>
    public static Uri ToHttp(Uri uri)
    {
        if (!IsValid(uri)) throw new ArgumentException("The address of a printer starts with ipp:// or ipps://.", nameof(uri));
        return new UriBuilder(uri)
        {
            Scheme = uri.Scheme == "ipps" ? Uri.UriSchemeHttps : Uri.UriSchemeHttp,
            Host = uri.IdnHost, // with the zone of a link-local address, unlike Uri.Host
            Port = uri.Port > 0 ? uri.Port : DefaultPort,
            UserName = "",
            Password = "",
        }.Uri;
    }

    /// <summary>The address as written in the messages. Without zone: it only has a meaning on this machine.</summary>
    internal static string ToAttribute(Uri uri) => new UriBuilder(uri) { UserName = "", Password = "" }.Uri.AbsoluteUri;
}
