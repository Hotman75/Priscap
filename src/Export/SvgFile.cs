using System.Buffers.Text;
using System.Globalization;
using System.Text;
using PrinterApp.Documents;

namespace PrinterApp.Export;

/// <summary>A drawing (SVG 1.1, W3C) that holds one picture, named in the older way that every program knows.</summary>
internal static class SvgFile
{
    /// <param name="page">In points.</param>
    public static void Write(PageSize page, ReadOnlySpan<byte> jpeg, Stream output)
    {
        var (width, height) = (Number(page.Width), Number(page.Height));
        output.Write(Encoding.UTF8.GetBytes(
            $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="{width}pt" height="{height}pt" viewBox="0 0 {width} {height}">
            <image width="{width}" height="{height}" preserveAspectRatio="none" xlink:href="data:image/jpeg;base64,
            """));
        var text = new byte[Base64.GetMaxEncodedToUtf8Length(jpeg.Length)];
        Base64.EncodeToUtf8(jpeg, text, out _, out var length);
        output.Write(text.AsSpan(0, length));
        output.Write("\"/>\n</svg>\n"u8);
    }

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
