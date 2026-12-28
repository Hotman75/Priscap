using System.Text;

namespace PrinterApp.PrinterSim.Models;

/// <summary>The data files built into the simulator: recordings of a real printer, and the generic models.</summary>
internal static class Recordings
{
    /// <summary>Put in the recordings in place of the address of the printer.</summary>
    private const string RecordedAddress = "192.0.2.10";

    public static byte[] Read(string name)
    {
        using var source = typeof(Recordings).Assembly.GetManifestResourceStream(name)
            ?? throw new FileNotFoundException("This file is not built into the simulator.", name);
        var data = new byte[source.Length];
        source.ReadExactly(data);
        return data;
    }

    public static string ReadText(string name) => Encoding.UTF8.GetString(Read(name));

    /// <summary>Makes the links of a recording lead to the simulated device.</summary>
    public static string Relocate(string text, int port) => text
        .Replace($"http://{RecordedAddress}", $"http://127.0.0.1:{port}", StringComparison.Ordinal)
        .Replace($"ipp://{RecordedAddress}", $"ipp://127.0.0.1:{port}", StringComparison.Ordinal)
        .Replace(RecordedAddress, "127.0.0.1", StringComparison.Ordinal);
}
