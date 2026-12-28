namespace PrinterApp.PrinterSim.Imaging;

/// <summary>Writes the compressed data bit by bit; a zero follows each FF byte, as the format requires.</summary>
internal sealed class JpegBitWriter(MemoryStream output)
{
    private uint _bits;
    private int _count;

    public void Write(int value, int length)
    {
        _bits = (_bits << length) | ((uint)value & ((1u << length) - 1));
        _count += length;
        while (_count >= 8)
        {
            _count -= 8;
            var ready = (byte)(_bits >> _count);
            output.WriteByte(ready);
            if (ready == 0xFF) output.WriteByte(0);
        }
    }

    /// <summary>Fills the last byte with ones.</summary>
    public void Flush() => Write(0x7F, 7);
}
