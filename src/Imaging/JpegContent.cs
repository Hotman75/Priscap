namespace PrinterApp.Imaging;

/// <summary>What the picture shows, which decides how much color detail is kept.</summary>
public enum JpegContent
{
    /// <summary>
    /// Text, drawings, screenshots. All the color detail is kept (4:4:4): halving it leaves a colored fringe around
    /// letters and thin lines, and paper shows it.
    /// </summary>
    Text,

    /// <summary>
    /// Photographs. The color detail is halved in both directions (4:2:0), as cameras do: the eye does not see it, and
    /// the file is much smaller to send and to decode.
    /// </summary>
    Photo,
}
