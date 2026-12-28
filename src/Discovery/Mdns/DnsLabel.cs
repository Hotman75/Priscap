using System.Buffers;
using System.Text;

namespace PrinterApp.Discovery.Mdns;

/// <summary>
/// One label as text. Some devices cut a long name in the middle of a character: a byte that is not
/// UTF-8 is kept as a lone surrogate (U+DC80 to U+DCFF), so that the name can be asked for unchanged.
/// </summary>
internal static class DnsLabel
{
    private const char KeptByte = '\uDC00', FirstKept = '\uDC80', LastKept = '\uDCFF';

    public static string Read(ReadOnlySpan<byte> bytes)
    {
        var text = new StringBuilder(bytes.Length);
        while (bytes.Length > 0)
        {
            if (Rune.DecodeFromUtf8(bytes, out var rune, out var length) == OperationStatus.Done) text.Append(rune.ToString());
            else foreach (var invalid in bytes[..length]) text.Append((char)(KeptByte + invalid));
            bytes = bytes[length..];
        }
        return text.ToString();
    }

    public static byte[] Write(string label)
    {
        var bytes = new ArrayBufferWriter<byte>();
        for (var text = label.AsSpan(); text.Length > 0;)
        {
            var isValid = Rune.DecodeFromUtf16(text, out var rune, out var length) == OperationStatus.Done;
            if (!isValid && text[0] is >= FirstKept and <= LastKept) bytes.Write<byte>([(byte)(text[0] - KeptByte)]);
            else bytes.Advance(rune.EncodeToUtf8(bytes.GetSpan(4)));
            text = text[length..];
        }
        return bytes.WrittenSpan.ToArray();
    }

    /// <summary>For people: what is not text becomes U+FFFD.</summary>
    public static string Show(string label) => string.Concat(label.EnumerateRunes());
}
