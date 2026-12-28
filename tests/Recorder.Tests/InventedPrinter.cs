using System.Text;
using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Http;

namespace PrinterApp.Recorder.Tests;

/// <summary>A printer full of private values, all invented.</summary>
internal sealed class InventedPrinter : IDisposable
{
    public const string Serial = "TH5AB1C2D3", Mac = "A4B5C6D7E8F9", Uuid = "1c852a4d-b800-1f08-abcd-a4b5c6d7e8f9";
    public const string Network = "Café & Co", Place = "Second floor, Zoé", Computer = "ZOE-LAPTOP", Address = "192.168.17.123", AddressV6 = "fe80::a6b5:c6ff:fed7:e8f9";
    public const string Cartridge = "8F3A77B1C0D94E52", Account = "zoe2718@hpeprint.com", CustomName = "Zoé's printer";

    /// <summary>In all the forms where they could be left.</summary>
    public static readonly string[] Secrets =
    [
        Serial, Mac, "A4:B5:C6:D7:E8:F9", "a4-b5-c6-d7-e8-f9", "D7E8F9", Uuid, Network, "Caf&#233; &amp; Co", "Café &amp; Co",
        Convert.ToHexString(Encoding.UTF8.GetBytes(Network)), Uri.EscapeDataString(Network), Place, Computer, Address, AddressV6, Cartridge, "zoe2718", CustomName, "Zoé",
    ];

    private readonly LoopbackServer _server;

    public InventedPrinter(bool isDamaged = false)
    {
        IsDamaged = isDamaged;
        _server = new(0, (request, _) =>
        {
            lock (Requests) Requests.Add(request);
            return Task.FromResult(Answer(request));
        });
        _server.Start();
    }

    public List<HttpRequest> Requests { get; } = [];

    public int Port => _server.Port;

    private bool IsDamaged { get; }

    public static byte[] Attributes { get; } = IppWriter.Write(new(new(2, 0), 0, 1,
    [
        new(IppTag.OperationAttributes, new IppAttributes().Add("attributes-charset", IppValue.Text(IppTag.Charset, "utf-8"))),
        new(IppTag.PrinterAttributes, new IppAttributes()
            .Add("printer-uri-supported", IppValue.Text(IppTag.Uri, $"ipp://{Address}/ipp/print"), IppValue.Text(IppTag.Uri, $"ipp://[{AddressV6}]/ipp/print"))
            .Add("printer-name", IppValue.Text(IppTag.Name, "HPD7E8F9"))
            .Add("printer-info", IppValue.Text(IppTag.Text, CustomName))
            .Add("printer-make-and-model", IppValue.Text(IppTag.Text, "HP Invented 1000"))
            .Add("printer-location", WithLanguage(Place))
            .Add("printer-wifi-ssid", IppValue.Text(IppTag.Name, Network))
            .Add("printer-uuid", IppValue.Text(IppTag.Uri, $"urn:uuid:{Uuid}"))
            .Add("printer-state", IppValue.Enum(3))
            .Add("printer-device-id", IppValue.Text(IppTag.Text, $"MFG:HP;MDL:Invented 1000;SN:{Serial};S:038000C484a00001;Z:05000001,2;"))
            .Add("printer-contact-col", IppValue.Collection(new IppAttributes().Add("contact-name", IppValue.Text(IppTag.Name, "Zoé"))))
            .Add("printer-input-tray", IppValue.FromRaw(IppTag.OctetString, Encoding.ASCII.GetBytes($"type=other;serial={Serial};"))))
    ]));

    private static IppValue WithLanguage(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return IppValue.FromRaw(IppTag.TextWithLanguage, (byte[])[0, 2, .. "fr"u8, 0, (byte)bytes.Length, .. bytes]);
    }

    private HttpResponse Answer(HttpRequest request) => request.Path switch
    {
        "/ipp/print" => HttpResponse.Content("application/ipp", IsDamaged ? Attributes[..^4] : Attributes),
        "/DevMgmt/ProductConfigDyn.xml" => Xml($"""
            <a:Config><a:MakeAndModel>Invented 1000</a:MakeAndModel><dd:SerialNumber PEID="1">{Serial}</dd:SerialNumber>
            <dd:ServiceID>28471</dd:ServiceID><dd:DeviceLocation>Zoé</dd:DeviceLocation><Revision>{Uuid.Replace("-", "", StringComparison.Ordinal)}</Revision></a:Config>
            """),
        "/DevMgmt/ConsumableConfigDyn.xml" => Xml($"<c><ConsumableID>{Cartridge}</ConsumableID><level>28</level></c>"),
        "/IoMgmt/Adapters" => Xml($"""
            <io><dd:Name>Wifi0</dd:Name><dd:MacAddress>{Mac}</dd:MacAddress><SSID>{Convert.ToHexStringLower(Encoding.UTF8.GetBytes(Network))}</SSID>
            <a>{Mac[..2]}:B5:C6:D7:E8:F9</a><b>a4-b5-c6-d7-e8-f9</b><Revision>Invented 1000 [D7E8F9]</Revision><Revision>Caf&#233; &amp; Co</Revision>
            <Revision>{Uri.EscapeDataString(Network)}</Revision><f>{Address}</f><g>{AddressV6}</g><mask>255.255.255.0</mask><Revision>1.3.6.1.4.1.11.2</Revision></io>
            """),
        "/WalkupScanToComp/WalkupScanToCompDestinations" => Xml($"<WalkupScanToCompDestinations><dd:Name>{Computer}</dd:Name></WalkupScanToCompDestinations>"),
        "/ePrint/ePrintConfigDyn.xml" => Xml($"<e><Revision>{Account}</Revision><Email>zoe@example.net</Email></e>"),
        "/DevMgmt/ProductStatusDyn.xml" => new(200) { Body = new byte[] { 0x1F, 0x8B, 0 }, ContentType = "text/xml", Headers = [("Content-Encoding", "gzip")] },
        "/DevMgmt/MediaCap.xml" => Xml("a\0b"),
        "/eSCL/ScannerCapabilities" => Xml($"<s><SerialNumber>12</SerialNumber><n>12</n><UUID>{Uuid}</UUID></s>"),
        _ => HttpResponse.Text(404, "Not found."),
    };

    private static HttpResponse Xml(string text) => new(200)
    {
        ContentType = "text/xml",
        Body = Encoding.UTF8.GetBytes(text),
        Headers = [("Server", $"HP HTTP Server; Invented; Serial Number: {Serial}; Built: 2020"), ("Set-Cookie", "sid=private-session")],
    };

    public void Dispose() => _server.Dispose();
}
