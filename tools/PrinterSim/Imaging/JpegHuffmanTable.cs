namespace PrinterApp.PrinterSim.Imaging;

/// <summary>A Huffman table as written in the file, and the code of each symbol.</summary>
internal sealed class JpegHuffmanTable
{
    /// <param name="counts">Number of codes of each length from 1 to 16, in hexadecimal.</param>
    /// <param name="symbols">In the order of their codes, in hexadecimal.</param>
    public JpegHuffmanTable(string counts, string symbols)
    {
        Counts = Convert.FromHexString(counts);
        Symbols = Convert.FromHexString(symbols);
        var (code, next) = (0, 0);
        for (var length = 1; length <= 16; length++, code <<= 1)
        {
            for (var i = 0; i < Counts[length - 1]; i++) Codes[Symbols[next++]] = (code++, length);
        }
    }

    public byte[] Counts { get; }

    public byte[] Symbols { get; }

    public (int Code, int Length)[] Codes { get; } = new (int, int)[256];
}
