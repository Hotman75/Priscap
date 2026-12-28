namespace PrinterApp.App.Ink;

/// <summary>What the end of a print tells about the ink around it.</summary>
internal enum PrintEnding
{
    /// <summary>It went to its end, or never began.</summary>
    Regular,

    /// <summary>It stopped on the way.</summary>
    Interrupted,

    /// <summary>Nobody knows whether it stopped on the way.</summary>
    Unclear,
}
