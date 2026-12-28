using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Printing;

internal static class IppRequestExtensions
{
    public static IppAttributes Operation(this IppMessage request) => request.Group(IppTag.OperationAttributes);

    /// <summary>The first value as text, or null.</summary>
    public static string? Text(this IppAttributes attributes, string name) =>
        attributes.TryGetFirst(name, out var value) ? value.ToString() : null;

    public static bool? Flag(this IppAttributes attributes, string name) =>
        attributes.TryGetFirst(name, out var value) ? value.AsBoolean() : null;

    public static int? Number(this IppAttributes attributes, string name) =>
        attributes.TryGetFirst(name, out var value) ? value.AsInteger() : null;

    public static bool Lists(this IppAttributes attributes, string name, string text) => attributes[name].Any(v => v.AsText() == text);

    /// <summary>Only this attribute, to show it in a refusal.</summary>
    public static IppAttributes Only(this IppAttributes attributes, string name) =>
        attributes.Contains(name) ? new IppAttributes().Add(name, attributes[name]) : new();
}
