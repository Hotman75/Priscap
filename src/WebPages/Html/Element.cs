using System.Globalization;
using System.Xml.Linq;
using PrinterApp.Export.Texts;

namespace PrinterApp.WebPages.Html;

/// <summary>Makes the elements of a page. Any text given here is escaped when the file is saved.</summary>
internal static class Element
{
    /// <param name="class">Null for none.</param>
    /// <param name="content">Elements, attributes and texts.</param>
    public static XElement Of(string name, string? @class, params object?[] content)
    {
        // The empty text gives it a closing tag, that a browser needs.
        var element = new XElement(name, "");
        if (@class is not null) element.SetAttributeValue("class", @class);
        element.Add([.. content.Select(c => c is string text ? OfficeFile.Clean(text) : c)]);
        return element;
    }

    /// <summary>One that never has a closing tag, such as an image.</summary>
    public static XElement Void(string name, string? @class, params XAttribute?[] attributes)
    {
        var element = new XElement(name);
        if (@class is not null) element.SetAttributeValue("class", @class);
        element.Add([.. attributes]);
        return element;
    }

    public static XAttribute Attribute(string name, string value) => new(name, OfficeFile.Clean(value));

    public static XAttribute Attribute(string name, double value) => new(name, Number(value));

    /// <returns>Rounded. Null for no value.</returns>
    public static string? Pixels(double? value) => value is { } v ? $"{Number(v)}px" : null;

    public static string Number(double value, string format = "0")
    {
        var text = value.ToString(format, CultureInfo.InvariantCulture);
        return text == "-0" ? "0" : text;
    }
}
