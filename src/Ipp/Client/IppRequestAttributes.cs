using PrinterApp.Ipp.Wire;

namespace PrinterApp.Ipp.Client;

/// <summary>Builds the operation attributes. The first ones have an order set by RFC 8011, section 4.1.4.</summary>
internal static class IppRequestAttributes
{
    public static IppAttributes Start(Uri printer, string? userName, int? jobId = null)
    {
        var attributes = new IppAttributes()
            .Add("attributes-charset", IppValue.Text(IppTag.Charset, "utf-8"))
            .Add("attributes-natural-language", IppValue.Text(IppTag.NaturalLanguage, "en"))
            .Add("printer-uri", IppValue.Text(IppTag.Uri, IppUri.ToAttribute(printer)));
        if (jobId is { } id) attributes.Add("job-id", IppValue.Integer(id));
        return attributes.AddText("requesting-user-name", IppTag.Name, userName);
    }

    public static IppAttributes AddText(this IppAttributes attributes, string name, IppTag tag, string? value) =>
        value is null ? attributes : attributes.Add(name, IppValue.Text(tag, value));

    public static IppAttributes AddKeywords(this IppAttributes attributes, string name, IReadOnlyList<string>? values) =>
        values is null or [] ? attributes : attributes.Add(name, [.. values.Select(IppValue.Keyword)]);

    public static IppAttributes AddTicket(this IppAttributes attributes, IppJobTicket ticket)
    {
        attributes.AddText("job-name", IppTag.Name, ticket.Name);
        return ticket.Fidelity is { } fidelity ? attributes.Add("ipp-attribute-fidelity", IppValue.Boolean(fidelity)) : attributes;
    }

    public static IppAttributes AddDocument(this IppAttributes attributes, IppDocument document) => attributes
        .AddText("document-name", IppTag.Name, document.Name)
        .AddText("compression", IppTag.Keyword, document.Compression)
        .AddText("document-format", IppTag.MimeMediaType, document.Format);
}
