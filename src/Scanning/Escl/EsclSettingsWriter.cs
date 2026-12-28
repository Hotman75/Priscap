using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace PrinterApp.Scanning.Escl;

/// <summary>Writes the request for a scan. The order of the elements is the one that real scanners accepted.</summary>
internal static class EsclSettingsWriter
{
    private const string OldestVersion = "2.0";

    private static readonly XNamespace Scan = "http://schemas.hp.com/imaging/escl/2011/05/03", Pwg = "http://www.pwg.org/schemas/2010/12/sm";

    /// <summary>The first version that knows the longer list of formats.</summary>
    private static readonly Version WithMoreFormats = new(2, 1);

    public static byte[] Write(ScanTicket ticket)
    {
        var version = Version.TryParse(ticket.Version, out var known) ? known : new(OldestVersion);
        var format = ticket.Format.MimeType();
        var settings = ticket.Settings;
        var root = new XElement(Scan + "ScanSettings",
            new XAttribute(XNamespace.Xmlns + "scan", Scan),
            new XAttribute(XNamespace.Xmlns + "pwg", Pwg),
            new XElement(Pwg + "Version", version),
            ticket.Intent is { } intent ? new XElement(Scan + "Intent", intent) : null,
            settings.Area is { } area ? Region(area) : null,
            new XElement(Pwg + "InputSource", settings.Source == ScanSource.Glass ? "Platen" : "Feeder"),
            new XElement(Scan + "ColorMode", ticket.ColorMode),
            new XElement(Scan + "XResolution", Text(settings.Resolution)),
            new XElement(Scan + "YResolution", Text(settings.Resolution)),
            new XElement(Pwg + "DocumentFormat", format),
            version >= WithMoreFormats ? new XElement(Scan + "DocumentFormatExt", format) : null,
            settings.Source == ScanSource.Glass ? null : new XElement(Scan + "Duplex", settings.Source == ScanSource.FeederTwoSided ? "true" : "false"));
        return Encoding.UTF8.GetBytes($"""<?xml version="1.0" encoding="UTF-8"?>{'\n'}{root}""");
    }

    private static XElement Region(ScanArea area) => new(Pwg + "ScanRegions", new XElement(Pwg + "ScanRegion",
        new XElement(Pwg + "ContentRegionUnits", "escl:ThreeHundredthsOfInches"),
        new XElement(Pwg + "XOffset", Text(area.Left)),
        new XElement(Pwg + "YOffset", Text(area.Top)),
        new XElement(Pwg + "Width", Text(area.Width)),
        new XElement(Pwg + "Height", Text(area.Height))));

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
