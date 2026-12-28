using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Models;

/// <summary>Turns the readable notation of the data files ("1-99", "600x600dpi") into typed IPP values.</summary>
internal static partial class AttributeNotation
{
    [GeneratedRegex(@"^(\d+)x(\d+)(dpi|dpcm)$")]
    private static partial Regex Resolution();

    [GeneratedRegex(@"^(\d+)-(\d+)$")]
    private static partial Regex Range();

    public static IppAttributes Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return Attributes(document.RootElement);
    }

    public static IppValue Text(string name, string text)
    {
        if (text is "<unsupported>") return IppValue.OutOfBand(IppTag.Unsupported);
        if (text is "<unknown>") return IppValue.OutOfBand(IppTag.Unknown);
        if (text is "<no-value>") return IppValue.OutOfBand(IppTag.NoValue);
        var tag = AttributeTypes.OfText(name);
        if (tag != IppTag.Keyword) return IppValue.Text(tag, text); // a name may look like a range
        if (Resolution().Match(text) is { Success: true } r)
            return IppValue.Resolution(Number(r.Groups[1]), Number(r.Groups[2]), r.Groups[3].Value == "dpi");
        if (Range().Match(text) is { Success: true } range) return IppValue.Range(Number(range.Groups[1]), Number(range.Groups[2]));
        return DateTime.TryParseExact(text, "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? Date(date) : IppValue.Keyword(text);
    }

    /// <param name="utc">The recordings have no time zone either: UTC by convention.</param>
    public static IppValue Date(DateTime utc)
    {
        var raw = new byte[11];
        BinaryPrimitives.WriteUInt16BigEndian(raw, (ushort)utc.Year);
        (raw[2], raw[3], raw[4], raw[5], raw[6]) = ((byte)utc.Month, (byte)utc.Day, (byte)utc.Hour, (byte)utc.Minute, (byte)utc.Second);
        raw[8] = (byte)'+';
        return IppValue.FromRaw(IppTag.DateTime, raw);
    }

    private static IppAttributes Attributes(JsonElement element)
    {
        var attributes = new IppAttributes();
        foreach (var property in element.EnumerateObject())
            attributes.Add(property.Name, [.. property.Value.EnumerateArray().Select(v => Value(property.Name, v))]);
        return attributes;
    }

    private static IppValue Value(string name, JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => IppValue.Collection(Attributes(value)),
        JsonValueKind.True or JsonValueKind.False => IppValue.Boolean(value.GetBoolean()),
        JsonValueKind.Number => AttributeTypes.IsEnum(name) ? IppValue.Enum(value.GetInt32()) : IppValue.Integer(value.GetInt32()),
        _ => Text(name, value.GetString()!),
    };

    private static int Number(Group digits) => int.Parse(digits.Value, CultureInfo.InvariantCulture);
}
