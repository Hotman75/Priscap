using System.Globalization;
using System.Xml.Linq;
using PrinterApp.PrinterSim.Imaging;

namespace PrinterApp.PrinterSim.Scanning;

/// <summary>What a client asked for, checked against the capabilities of the scanner.</summary>
internal sealed record ScanSettings(string Source, ScanArea Area, int Resolution, bool InColor, string Format)
{
    private const string Unit = "ThreeHundredthsOfInches";

    /// <exception cref="InvalidXmlException">This is not a request for a scan.</exception>
    /// <exception cref="RefusedSettingsException">The scanner cannot do it.</exception>
    public static ScanSettings Read(ReadOnlyMemory<byte> xml, IReadOnlyDictionary<string, ScanSource> sources)
    {
        var root = EsclXml.Parse(xml);
        if (root.Name.LocalName != "ScanSettings") throw new InvalidXmlException("ScanSettings expected.");
        var name = root.Text("InputSource") ?? ScanSource.Glass;
        if (!sources.TryGetValue(name, out var source)) throw new RefusedSettingsException("This source does not exist.");

        var area = ReadArea(root, source);
        var resolution = Number(root, "XResolution", 300);
        if (resolution != Number(root, "YResolution", resolution) || !source.Resolutions.Contains(resolution))
            throw new RefusedSettingsException("This resolution is not supported.");
        var mode = root.Text("ColorMode") ?? "RGB24";
        if (!source.ColorModes.Contains(mode)) throw new RefusedSettingsException("This colour mode is not supported.");
        var format = root.Text("DocumentFormatExt") ?? root.Text("DocumentFormat") ?? "image/jpeg";
        if (!source.Formats.Contains(format)) throw new RefusedSettingsException("This format is not supported.");
        return new(name, area, resolution, mode != "Grayscale8", format);
    }

    private static ScanArea ReadArea(XElement root, ScanSource source)
    {
        var regions = root.All("ScanRegion").ToList();
        if (regions.Count == 0) return new(0, 0, source.MaximumWidth, source.MaximumHeight);
        if (regions.Count > 1) throw new RefusedSettingsException("Only one region per page.");
        var region = regions[0];
        if ((region.Text("ContentRegionUnits") ?? Unit).Split(':')[^1] != Unit) throw new RefusedSettingsException("This unit is not supported.");

        int x = Number(region, "XOffset", 0), y = Number(region, "YOffset", 0);
        var isInside = x >= 0 && y >= 0 && x <= source.MaximumWidth && y <= source.MaximumHeight;
        if (!isInside) throw new RefusedSettingsException("The region is out of bounds.");
        int width = Number(region, "Width", source.MaximumWidth - x), height = Number(region, "Height", source.MaximumHeight - y);
        if (width < source.MinimumWidth || width > source.MaximumWidth - x || height < source.MinimumHeight || height > source.MaximumHeight - y)
            throw new RefusedSettingsException("The region is out of bounds.");
        return new(x, y, width, height);
    }

    private static int Number(XElement parent, string name, int usual)
    {
        if (parent.Text(name) is not { } text) return usual;
        return int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            ? number : throw new RefusedSettingsException($"{name} is not a number.");
    }
}
