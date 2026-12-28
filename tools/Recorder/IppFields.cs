using PrinterApp.Ipp.Wire;
using PrinterApp.Recorder.Privacy;

namespace PrinterApp.Recorder;

/// <summary>The text values of an IPP message.</summary>
internal static class IppFields
{
    /// <exception cref="IppFormatException">The message is damaged.</exception>
    public static IReadOnlyList<Field> Read(ReadOnlySpan<byte> message)
    {
        var fields = new List<Field>();
        Rewrite(message, field =>
        {
            fields.Add(field);
            return field.Value;
        });
        return fields;
    }

    /// <summary>Changes the text values.</summary>
    /// <exception cref="IppFormatException">The message is damaged.</exception>
    public static byte[] Rewrite(ReadOnlySpan<byte> message, Func<Field, string> change) => IppValues.Rewrite(
        message,
        (name, tag, value) => HasText(tag) ? Change(tag, value, text => change(new(name, text, Origin(tag)))) : value);

    private static bool HasText(IppTag tag) =>
        tag is IppTag.OctetString or IppTag.TextWithLanguage or IppTag.NameWithLanguage || ((byte)tag is >= 0x40 and < 0x60 && tag != IppTag.MemberName);

    private static FieldOrigin Origin(IppTag tag) =>
        tag is IppTag.OctetString or IppTag.TextWithLanguage or IppTag.NameWithLanguage or IppTag.Text or IppTag.Name or IppTag.Uri
            ? FieldOrigin.Ipp : FieldOrigin.IppKeyword;

    private static ReadOnlySpan<byte> Change(IppTag tag, ReadOnlySpan<byte> value, Func<string, string> change)
    {
        if (tag is not (IppTag.TextWithLanguage or IppTag.NameWithLanguage)) return ByteText.ToBytes(change(ByteText.FromBytes(value)));
        using var output = new MemoryStream();
        var position = 0;
        if (IppValue.FromRaw(tag, value.ToArray()).AsText() is null) throw new IppFormatException("A text with a language is damaged.");
        IppValues.WriteBlock(output, IppValues.Block(value, ref position));
        IppValues.WriteBlock(output, ByteText.ToBytes(change(ByteText.FromBytes(IppValues.Block(value, ref position)))));
        return output.ToArray();
    }
}
