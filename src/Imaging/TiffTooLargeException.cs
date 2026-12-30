namespace PrinterApp.Imaging;

/// <summary>A TIFF file cannot hold more than four gigabytes.</summary>
public sealed class TiffTooLargeException : Exception
{
    public TiffTooLargeException() : base("The pages do not fit in one TIFF file.")
    {
    }

    public TiffTooLargeException(string message) : base(message)
    {
    }

    public TiffTooLargeException(string message, Exception inner) : base(message, inner)
    {
    }
}
