using System.Text;
using System.Text.Json;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>One form to compare the values of an answer with those of a recording.</summary>
internal static class Notation
{
    public static string Of(IEnumerable<IppValue> values) => string.Join(" | ", values.Select(Of));

    public static string Of(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Array => string.Join(" | ", value.EnumerateArray().Select(Of)),
        JsonValueKind.Object => $"{{{string.Join("; ", value.EnumerateObject().Select(p => $"{p.Name}={Of(p.Value)}"))}}}",
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => value.ToString(),
    };

    private static string Of(IppValue value) => value.Members is { } members
        ? $"{{{string.Join("; ", members.Select(a => $"{a.Name}={Of(a.Values)}"))}}}"
        : value.Tag switch
        {
            IppTag.OctetString => Encoding.UTF8.GetString(value.Raw.Span),
            IppTag.DateTime => Date(value.Raw.Span),
            _ => value.ToString(),
        };

    /// <summary>The recording kept neither the tenths of a second nor the time zone.</summary>
    private static string Date(ReadOnlySpan<byte> raw) =>
        $"{raw[0] << 8 | raw[1]:0000}-{raw[2]:00}-{raw[3]:00}T{raw[4]:00}:{raw[5]:00}:{raw[6]:00}";
}
