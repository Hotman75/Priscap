using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Announcing;

namespace PrinterApp.PrinterSim.Models;

/// <summary>The service a printer offers, from its own attributes (Bonjour Printing Specification 1.2.1).</summary>
internal static class PrinterAnnouncement
{
    public static AnnouncedService Describe(IppAttributes printer, int port)
    {
        var name = Text("printer-dns-sd-name");
        var text = new Dictionary<string, string>
        {
            ["txtvers"] = "1",
            ["qtotal"] = "1",
            ["rp"] = "ipp/print",
            ["ty"] = Text("printer-make-and-model"),
            ["note"] = Text("printer-location"),
            ["product"] = $"({Text("printer-make-and-model")})",
            ["pdl"] = string.Join(',', printer["document-format-supported"].Select(v => v.ToString()).Where(f => f != "application/octet-stream")),
            ["adminurl"] = Text("printer-more-info"),
            ["UUID"] = Text("printer-uuid").Replace("urn:uuid:", "", StringComparison.Ordinal),
            ["Color"] = Flag(printer["color-supported"] is [var color, ..] && color.AsBoolean() == true),
            ["Duplex"] = Flag(printer["sides-supported"].Count > 1),
        };
        // An AirPrint printer has this key and this subtype; the others have neither.
        var urf = string.Join(',', printer["urf-supported"]);
        if (urf.Length > 0) text["URF"] = urf;
        IReadOnlyList<string> subtypes = urf.Length > 0 ? ["_universal", "_print"] : ["_print"];
        return new(name, "_ipp._tcp", subtypes, port, text);

        string Text(string attribute) => printer[attribute] is [var value, ..] ? value.ToString() : "";
    }

    private static string Flag(bool value) => value ? "T" : "F";
}
