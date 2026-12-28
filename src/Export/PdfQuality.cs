namespace PrinterApp.Export;

public enum PdfQuality
{
    /// <summary>Pages are written as they are; only those that were straightened are drawn, as finely as they came.</summary>
    Original,

    /// <summary>Clean on paper and on screen.</summary>
    Standard,

    /// <summary>To be sent and read on a screen.</summary>
    Small,
}
