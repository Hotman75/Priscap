using System.Buffers.Binary;
using System.Text.RegularExpressions;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Recorder.Usage;

/// <summary>Neutralises the usage data of an IPP answer.</summary>
internal static partial class IppUsage
{
    /// <summary>Midnight UTC of <see cref="UsageRules.Day"/>, as RFC 2579 writes it.</summary>
    private static readonly byte[] Day = [0x07, 0xD0, 1, 1, 0, 0, 0, 0, (byte)'+', 0, 0];

    [GeneratedRegex("^printer-(?:impressions|media-sheets|pages|images)-|-completed(?:-col)?$")]
    private static partial Regex Counter();

    [GeneratedRegex("^printer-.*-time$")]
    private static partial Regex Time();

    /// <exception cref="IppFormatException">The message is damaged.</exception>
    public static byte[] Neutralize(ReadOnlySpan<byte> message) => IppValues.Rewrite(message, Neutral);

    private static ReadOnlySpan<byte> Neutral(string name, IppTag tag, ReadOnlySpan<byte> value) => tag switch
    {
        IppTag.DateTime => Day,
        IppTag.NaturalLanguage when name is "natural-language-configured" or "attributes-natural-language" => ByteText.ToBytes(UsageRules.Language),
        IppTag.TextWithLanguage or IppTag.NameWithLanguage => InNeutralLanguage(value),
        IppTag.Integer when name == "printer-up-time" => Integer(UsageRules.UpTime),
        IppTag.Integer when (Counter().IsMatch(name) || Time().IsMatch(name)) && BinaryPrimitives.ReadInt32BigEndian(value) > 0 => Integer(UsageRules.Count),
        _ => value,
    };

    private static ReadOnlySpan<byte> InNeutralLanguage(ReadOnlySpan<byte> value)
    {
        var position = 0;
        IppValues.Block(value, ref position);
        using var output = new MemoryStream();
        IppValues.WriteBlock(output, ByteText.ToBytes(UsageRules.Language));
        output.Write(value[position..]);
        return output.ToArray();
    }

    private static byte[] Integer(int value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        return bytes;
    }
}
