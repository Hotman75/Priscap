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

    /// <summary>Without the name, which may say a lot: this text can end up in a log.</summary>
    public override string ToString() => $"{nameof(IppJobTicket)} with {Attributes.Count} attributes";
}

/// <param name="Content">Read from its current position, and left open.</param>
/// <param name="Format">Its MIME type, such as "image/pwg-raster".</param>
public sealed record IppDocument(Stream Content, string Format)
{
    public string? Name { get; init; }

    /// <summary>Set only if the content is already compressed, for example "gzip".</summary>
    public string? Compression { get; init; }

    /// <summary>Replaces <see cref="IppClientOptions.DocumentStallTimeout"/> for this document.</summary>
    public TimeSpan? StallTimeout { get; init; }

    /// <summary>Without the name, for the same reason as <see cref="IppJobTicket"/>.</summary>
    public override string ToString() => $"{nameof(IppDocument)} in {Format}";
}
