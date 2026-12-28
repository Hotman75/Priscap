using System.Xml.Linq;
using PrinterApp.PrinterSim.Announcing;
using PrinterApp.PrinterSim.Scanning;

namespace PrinterApp.PrinterSim.Models;

/// <summary>The service a scanner offers, from its own capabilities (Mopria eSCL).</summary>
internal static class ScannerAnnouncement
{
    /// <param name="name">The name shown to people; that of the model when null.</param>
    public static AnnouncedService Describe(ReadOnlyMemory<byte> capabilities, string? name, int port)
    {
        var root = EsclXml.Parse(capabilities);
        var sources = ScanSource.ReadAll(capabilities);
        var model = First(root, "MakeAndModel");
        var colors = sources.Values.SelectMany(s => s.ColorModes).ToHashSet();
        var text = new Dictionary<string, string>
        {
            ["txtvers"] = "1",
            ["vers"] = First(root, "Version"),
            ["rs"] = "eSCL",
            ["ty"] = model,
            ["note"] = "",
            ["pdl"] = string.Join(',', sources.Values.SelectMany(s => s.Formats).Distinct().Where(f => f != "application/octet-stream").Order()),
            ["UUID"] = First(root, "UUID"),
            ["adminurl"] = $"http://127.0.0.1:{port}/",
            ["cs"] = string.Join(',', new[] { ("Grayscale8", "grayscale"), ("RGB24", "color"), ("BlackAndWhite1", "binary") }
                .Where(c => colors.Contains(c.Item1)).Select(c => c.Item2)),
            ["is"] = string.Join(',', sources.Keys.Select(s => s == ScanSource.Glass ? "platen" : "adf")),
            ["duplex"] = root.All("AdfDuplexInputCaps").Any() ? "T" : "F",
        };
        return new(name ?? model, "_uscan._tcp", [], port, text);
    }

    private static string First(XElement root, string name) => root.All(name).FirstOrDefault()?.Value.Trim() ?? "";
}
