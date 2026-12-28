using PrinterApp.Ipp.Wire;

namespace PrinterApp.Ipp.Client;

/// <summary>What is asked for a job, apart from its document.</summary>
public sealed record IppJobTicket
{
    public string? Name { get; init; }

    /// <summary>True: the printer must refuse the job rather than print it differently.</summary>
    public bool? Fidelity { get; init; }

    /// <summary>Copies, paper, quality and so on.</summary>
    public IppAttributes Attributes { get; init; } = new();
}

/// <param name="Content">Read from its current position, and left open.</param>
/// <param name="Format">Its MIME type, such as "image/pwg-raster".</param>
public sealed record IppDocument(Stream Content, string Format)
{
    public string? Name { get; init; }

    /// <summary>Set only if the content is already compressed, for example "gzip".</summary>
    public string? Compression { get; init; }
}
