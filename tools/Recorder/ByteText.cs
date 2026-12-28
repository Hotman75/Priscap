using System.Text;

namespace PrinterApp.Recorder;

/// <summary>
/// Text with one character per byte, whatever the encoding: what is replaced in it is replaced in
/// the bytes, and everything else stays as received.
/// </summary>
internal static class ByteText
{
    public static string FromBytes(ReadOnlySpan<byte> bytes) => Encoding.Latin1.GetString(bytes);

    public static byte[] ToBytes(string text) => Encoding.Latin1.GetBytes(text);

    /// <summary>The bytes of a readable text, in UTF-8.</summary>
    public static string FromReadable(string text) => FromBytes(Encoding.UTF8.GetBytes(text));

    public static string ToReadable(string text) => Encoding.UTF8.GetString(ToBytes(text));
}
