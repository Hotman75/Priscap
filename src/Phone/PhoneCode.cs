using System.Globalization;
using System.Text;
using QRCoder;

namespace PrinterApp.Phone;

/// <summary>The code that the camera of the phone reads.</summary>
/// <param name="Size">How many squares on each side. The margin is not included.</param>
/// <param name="Outline">The dark squares, as the path of an SVG where each square is one unit wide.</param>
public sealed record PhoneCode(int Size, string Outline)
{
    /// <summary>Around the code that the library draws.</summary>
    private const int Margin = 4;

    public static PhoneCode Of(string address)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(address, QRCodeGenerator.ECCLevel.M);
        var rows = data.ModuleMatrix;
        var size = rows.Count - (2 * Margin);
        var outline = new StringBuilder();
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var start = x;
                while (x < size && rows[y + Margin][x + Margin]) x++;
                // A whole run at once: neighbors drawn one by one leave a thin line between them.
                if (x > start) outline.Append(CultureInfo.InvariantCulture, $"M{start} {y}h{x - start}v1h-{x - start}z");
            }
        }
        return new(size, outline.ToString());
    }
}
