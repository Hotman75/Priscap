using System.Xml.Linq;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages.Html;

/// <summary>Writes what can be filled in, ticked or pressed.</summary>
internal sealed class ControlWriter(PageContext page)
{
    /// <summary>In CSS pixels. A higher field is for several lines.</summary>
    private const double Tall = 60;

    /// <summary>Shared by round boxes that follow each other: only one of them can be ticked. Null when the next one starts a choice.</summary>
    private string? _choice;

    /// <summary>What comes next is about something else.</summary>
    public void EndChoice() => _choice = null;

    public XElement Write(Field field, double? above)
    {
        var (frame, label) = (field.Frame, field.Label);
        var (name, labels) = Name(label);
        var style = page.Styles.Class("input",
            ("border", $"{Element.Pixels(Math.Max(1, frame.Thickness - 0.7))} {(frame.IsDashed ? "dashed" : "solid")} {page.Styles.Color(frame.Line)}"),
            ("border-radius", Element.Pixels(Math.Max(frame.Radius, 2))),
            ("height", Element.Pixels(frame.Box.Height)),
            ("margin-top", label is null ? null : Element.Pixels(Math.Max(0, frame.Box.Y - label.Box.Bottom))));
        var input = frame.Box.Height > Tall ? Element.Of("textarea", style, labels) : Element.Void("input", style, [Element.Attribute("type", "text"), .. labels]);
        return Element.Of("div", page.Styles.Class("field", ("margin-top", Element.Pixels(above)), ("width", "100%")), Label(label, name), input);
    }

    public XElement Write(Tick tick, double? above)
    {
        var (box, label) = (tick.Frame.Box, tick.Label);
        var (name, labels) = Name(label);
        if (tick.IsRound) labels[1] = new("name", _choice ??= name);
        var input = Element.Void("input",
            page.Styles.Class("tick", ("width", Element.Pixels(box.Width)), ("height", Element.Pixels(box.Height)), ("margin", "0"), ("flex", "none")),
            [Element.Attribute("type", tick.IsRound ? "radio" : "checkbox"), .. labels]);
        var style = page.Styles.Class("choice",
            ("margin-top", Element.Pixels(above)), ("display", "flex"), ("align-items", "center"),
            ("gap", Element.Pixels(label is null ? 8 : Math.Max(4, label.Box.X - box.Right))));
        return Element.Of("div", style, input, Label(label, name));
    }

    public XElement Write(Button button, double? above)
    {
        var surface = button.Surface;
        var background = page.BackgroundOf(surface) ?? "transparent";
        var line = surface.Line is { } shade ? page.Styles.Color(shade) : null;
        var style = page.Styles.Class("button",
            ("margin-top", Element.Pixels(above)),
            ("background", background),
            ("color", page.Styles.Color(button.Color)),
            ("border", line is null || line == background ? "0" : $"{Element.Pixels(Math.Max(1, surface.Thickness - 1))} {(surface.IsDashed ? "dashed" : "solid")} {line}"),
            ("border-radius", Element.Pixels(surface.Radius)),
            ("min-width", Element.Pixels(button.Box.Width)),
            ("min-height", Element.Pixels(button.Box.Height)),
            ("font-weight", button.Look.IsBold ? "700" : null),
            ("font-style", button.Look.IsItalic ? "italic" : null),
            ("font-size", page.SizeOf(button.Look)));
        return Element.Of("button", style, Element.Attribute("type", "button"), button.Text);
    }

    private (string Name, XAttribute[] Labels) Name(Passage? label)
    {
        var name = page.Ids.Take(label?.Text ?? "");
        List<XAttribute> labels = [new("id", name), new("name", name)];
        if (label is null) labels.Add(Element.Attribute("aria-label", page.Wording.UnnamedField));
        return (name, [.. labels]);
    }

    private XElement? Label(Passage? label, string name) => label is null ? null : Element.Of("label",
        page.Styles.Class("label", ("color", page.ColorOf(label.Color)), ("font-size", page.SizeOf(label.Look)), ("font-weight", label.Look.IsBold ? "700" : null),
            ("font-style", label.Look.IsItalic ? "italic" : null)),
        new XAttribute("for", name), PassageWriter.WriteText(label));
}
