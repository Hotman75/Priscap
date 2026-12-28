namespace PrinterApp.Imaging;

/// <param name="Resolution">In pixels per inch. Some printers compute the printed size from it.</param>
/// <param name="Quality">From 1 to 100.</param>
public sealed record JpegSettings(int Resolution, int Quality = 90, JpegContent Content = JpegContent.Text);
