namespace PrinterApp.Snmp;

public sealed record SnmpOptions
{
    /// <summary>The word that nearly every printer accepts for reading.</summary>
    public string Community { get; init; } = "public";

    public int Port { get; init; } = 161;

    /// <summary>For one question. A question without an answer is asked again, twice at most.</summary>
    public TimeSpan AnswerTimeout { get; init; } = TimeSpan.FromSeconds(0.8);

    /// <summary>For everything read from one device.</summary>
    public TimeSpan TotalTimeout { get; init; } = TimeSpan.FromSeconds(8);

    /// <summary>For one table: a device that never ends its list must not hold the app.</summary>
    public int MaximumRows { get; init; } = 64;

    /// <summary>Leaves out the community, which may be a password.</summary>
    public override string ToString() => nameof(SnmpOptions);
}
