using System.Globalization;
using System.Net;
using PrinterApp.Recorder.Reading;

namespace PrinterApp.Recorder;

/// <summary>The command line.</summary>
internal sealed record RecorderOptions(PrinterAddress Printer, string Output, IReadOnlyList<string> OtherPaths)
{
    public const string Usage = """
        Records what a printer says about itself, without anything private. The printer is only read.

          <address> <output folder>     the IP address of the printer, and a new or empty folder
          --ipp-port <number>           631 by default
          --http-port <number>          80 by default
          --escl-port <number>          8080 by default
          --path <path>                 another XML page to read; may be repeated
        """;

    /// <exception cref="ArgumentException">The command line is invalid. The message does not repeat the address.</exception>
    public static RecorderOptions Parse(IReadOnlyList<string> arguments)
    {
        if (arguments.Count < 2 || !IPAddress.TryParse(arguments[0], out var ip)) throw new ArgumentException("An IP address and a folder are needed.");
        var printer = new PrinterAddress(ip);
        var paths = new List<string>();
        for (var i = 2; i < arguments.Count; i += 2)
        {
            if (i + 1 == arguments.Count) throw new ArgumentException($"\"{arguments[i]}\" needs a value.");
            var value = arguments[i + 1];
            switch (arguments[i])
            {
                case "--ipp-port": printer = printer with { IppPort = Port(value) }; break;
                case "--http-port": printer = printer with { HttpPort = Port(value) }; break;
                case "--escl-port": printer = printer with { ScannerPort = Port(value) }; break;
                case "--path" when RecordedPaths.IsAllowed(value): paths.Add(value); break;
                case "--path": throw new ArgumentException("Only XML pages can be read.");
                default: throw new ArgumentException($"\"{arguments[i]}\" is not an option.");
            }
        }
        return new(printer, arguments[1], paths);
    }

    private static int Port(string value) =>
        ushort.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port > 0
            ? port : throw new ArgumentException($"\"{value}\" is not a port.");
}
