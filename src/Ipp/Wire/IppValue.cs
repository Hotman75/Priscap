using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace PrinterApp.Ipp.Wire;

public readonly record struct IppResolution(int X, int Y, bool PerInch);

public readonly record struct IppRange(int Lower, int Upper);

/// <summary>
/// One typed value. The bytes are kept as received, so a value can always be written back
/// unchanged. The typed readers return null when the value is of another type.
/// </summary>
public sealed class IppValue
{
    private const byte DotsPerInch = 3, DotsPerCentimeter = 4;

    private IppValue(IppTag tag, ReadOnlyMemory<byte> raw, IppAttributes? members = null) =>
        (Tag, Raw, Members) = (tag, raw, members);

    public IppTag Tag { get; }

    /// <summary>Empty for a collection.</summary>
    public ReadOnlyMemory<byte> Raw { get; }

    /// <summary>The members of a collection, null for any other type.</summary>
    public IppAttributes? Members { get; }

    /// <summary>"unsupported", "unknown" or "no-value": the attribute exists but has no value.</summary>
    public bool IsOutOfBand => (byte)Tag is >= 0x10 and < 0x20;

    public int? AsInteger() =>
        Tag is IppTag.Integer or IppTag.Enum && Raw.Length == 4 ? BinaryPrimitives.ReadInt32BigEndian(Raw.Span) : null;

    public bool? AsBoolean() => Tag == IppTag.Boolean && Raw.Length == 1 ? Raw.Span[0] != 0 : null;

    public IppResolution? AsResolution() =>
        Tag == IppTag.Resolution && Raw.Length == 9
            ? new(BinaryPrimitives.ReadInt32BigEndian(Raw.Span), BinaryPrimitives.ReadInt32BigEndian(Raw.Span[4..]), Raw.Span[8] == DotsPerInch)
            : null;

    public IppRange? AsRange() =>
        Tag == IppTag.RangeOfInteger && Raw.Length == 8
            ? new(BinaryPrimitives.ReadInt32BigEndian(Raw.Span), BinaryPrimitives.ReadInt32BigEndian(Raw.Span[4..]))
            : null;

    /// <summary>The text of any character-string type, without its language.</summary>
    public string? AsText()
    {
        if (Tag is IppTag.TextWithLanguage or IppTag.NameWithLanguage) return TextAfterLanguage();
        return (byte)Tag is >= 0x40 and < 0x60 ? Encoding.UTF8.GetString(Raw.Span) : null;
    }

    private string? TextAfterLanguage()
    {
        var raw = Raw.Span;
        if (raw.Length < 2) return null;
        var start = 2 + BinaryPrimitives.ReadUInt16BigEndian(raw);
        if (raw.Length < start + 2) return null;
        var length = BinaryPrimitives.ReadUInt16BigEndian(raw[start..]);
        return raw.Length < start + 2 + length ? null : Encoding.UTF8.GetString(raw.Slice(start + 2, length));
    }

    public static IppValue FromRaw(IppTag tag, ReadOnlyMemory<byte> raw) =>
        tag == IppTag.Collection ? throw new ArgumentException("A collection has members, not bytes.", nameof(tag)) : new(tag, raw);

    public static IppValue Collection(IppAttributes members) => new(IppTag.Collection, default, members);

    public static IppValue OutOfBand(IppTag tag) => new(tag, default);

    public static IppValue Integer(int value) => new(IppTag.Integer, Bytes(value));

    public static IppValue Enum(int value) => new(IppTag.Enum, Bytes(value));

    public static IppValue Boolean(bool value) => new(IppTag.Boolean, new[] { value ? (byte)1 : (byte)0 });

    public static IppValue Range(int lower, int upper) => new(IppTag.RangeOfInteger, (byte[])[.. Bytes(lower), .. Bytes(upper)]);

    public static IppValue Resolution(int x, int y, bool perInch = true) =>
        new(IppTag.Resolution, (byte[])[.. Bytes(x), .. Bytes(y), perInch ? DotsPerInch : DotsPerCentimeter]);

    public static IppValue Text(IppTag tag, string value) => new(tag, Encoding.UTF8.GetBytes(value));

    public static IppValue Keyword(string value) => Text(IppTag.Keyword, value);

    private static byte[] Bytes(int value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        return bytes;
    }

    /// <summary>Readable form, for the command line and the tests.</summary>
    public override string ToString()
    {
        if (Members is not null) return "{" + string.Join(", ", Members) + "}";
        if (AsInteger() is { } integer) return integer.ToString(CultureInfo.InvariantCulture);
        if (AsBoolean() is { } boolean) return boolean ? "true" : "false";
        if (AsRange() is { } range) return string.Create(CultureInfo.InvariantCulture, $"{range.Lower}-{range.Upper}");
        if (AsResolution() is { } r) return string.Create(CultureInfo.InvariantCulture, $"{r.X}x{r.Y}{(r.PerInch ? "dpi" : "dpcm")}");
        return AsText() ?? Tag switch
        {
            IppTag.Unsupported => "<unsupported>",
            IppTag.Unknown => "<unknown>",
            IppTag.NoValue => "<no-value>",
            _ => "0x" + Convert.ToHexStringLower(Raw.Span),
        };
    }
}
