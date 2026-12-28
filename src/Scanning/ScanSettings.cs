namespace PrinterApp.Scanning;

public enum ScanColor
{
    Color,
    Gray,
}

/// <summary>Lets the scanner choose its own treatment of the picture.</summary>
public enum ScanContent
{
    Document,
    Photo,
}

/// <summary>What the user wants, whatever the scanner can do.</summary>
public sealed record ScanSettings
{
    public ScanSource Source { get; init; }

    public ScanColor Color { get; init; }

    public ScanContent Content { get; init; }

    /// <summary>In dots per inch.</summary>
    public int Resolution { get; init; } = 300;

    /// <summary>Null for everything the source can see.</summary>
    public ScanArea? Area { get; init; }
}
