namespace PrinterApp.Ipp.Tests;

/// <summary>A document whose length is unknown and that can be read once, like a page being drawn.</summary>
internal sealed class ForwardStream(byte[] data) : MemoryStream(data)
{
    public override bool CanSeek => false;
}
