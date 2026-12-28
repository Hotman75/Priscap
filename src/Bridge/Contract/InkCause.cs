namespace PrinterApp.Bridge.Contract;

/// <summary>What a printer was doing when it used ink to look after its head.</summary>
public enum InkCause
{
    /// <summary>Too long went by between two readings, with pages printed: several causes are mixed.</summary>
    Unseen,

    /// <summary>Around a print that followed another within a day.</summary>
    Print,

    /// <summary>Around the first print after a day or more.</summary>
    PrintAfterRest,

    /// <summary>Around a print that stopped on the way, or did not reach its end.</summary>
    Interrupted,

    /// <summary>It was turned on.</summary>
    TurnedOn,

    /// <summary>Nothing was printed: it decided alone.</summary>
    Alone,

    /// <summary>The cartridge was almost empty.</summary>
    LowInk,

    /// <summary>A cartridge was put in.</summary>
    NewCartridge,
}
