using PrinterApp.PrinterSim.Http;
using PrinterApp.PrinterSim.Imaging;

namespace PrinterApp.PrinterSim.Models;

/// <summary>The pictures announced by the recorded attributes. The real ones belong to the maker: these are drawn here.</summary>
internal static class HpPictures
{
    private static readonly Dictionary<string, int> Sides = new()
    {
        ["/webApps/images/printer-small.png"] = 48,
        ["/webApps/images/printer.png"] = 128,
        ["/webApps/images/printer-large.png"] = 512,
    };

    /// <returns>Null if the path is not one of these pictures.</returns>
    public static HttpResponse? Answer(HttpRequest request)
    {
        if (!Sides.TryGetValue(request.Path, out var side)) return null;
        return request.IsRead ? HttpResponse.Content("image/png", PngEncoder.Encode(Draw(side), 96)) : HttpResponse.MethodNotAllowed("GET, HEAD");
    }

    /// <summary>A dark box with a sheet above it and another one below.</summary>
    private static PixelImage Draw(int side)
    {
        var pixels = new byte[side * side * 3];
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
                pixels.AsSpan((y * side + x) * 3, 3).Fill(Shade((double)x / side, (double)y / side));
        return new(side, side, 3, pixels);
    }

    private static byte Shade(double x, double y) => (x, y) switch
    {
        ( > 0.3 and < 0.7, > 0.15 and < 0.35) => 250,
        ( > 0.25 and < 0.75, > 0.6 and < 0.8) => 250,
        ( > 0.1 and < 0.9, > 0.35 and < 0.72) => 45,
        _ => 225,
    };
}
