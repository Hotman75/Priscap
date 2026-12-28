using System.Net;

namespace PrinterApp.Recorder.Reading;

/// <summary>Where the printer answers. An address and not a name: nothing is asked to a name server.</summary>
internal sealed record PrinterAddress(IPAddress Ip, int IppPort = 631, int HttpPort = 80, int ScannerPort = 8080)
{
    public const string IppPath = "/ipp/print";

    /// <param name="port">0 for the usual port.</param>
    public Uri Uri(int port, string path) => new UriBuilder("http", Ip.ToString(), port == 0 ? 80 : port, path).Uri;
}
