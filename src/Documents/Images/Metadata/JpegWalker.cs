using System.Buffers.Binary;

namespace PrinterApp.Documents.Images.Metadata;

/// <summary>Goes through a whole JPEG in memory, up to its true end: phones hide videos and other pictures after it.</summary>
internal ref struct JpegWalker(ReadOnlySpan<byte> jpeg)
{
    public const byte StartOfScan = 0xDA;
    private const byte StartOfImage = 0xD8;
    private const byte EndOfImage = 0xD9;

    private readonly ReadOnlySpan<byte> _jpeg = jpeg;
    private int _position = jpeg is [0xFF, StartOfImage, ..] ? 2 : jpeg.Length;

    /// <summary>Of the part just read. Zero for the end of the image.</summary>
    public byte Marker { get; private set; }

    /// <summary>The marker, its length, its content, then the pixels that follow a start of scan.</summary>
    public ReadOnlySpan<byte> Part { get; private set; }

    /// <summary>Without the marker, the length or the pixels.</summary>
    public ReadOnlySpan<byte> Content { get; private set; }

    /// <returns>False when the file is cut or damaged before its end.</returns>
    public bool MoveNext()
    {
        while (_position + 1 < _jpeg.Length && _jpeg[_position] == 0xFF && _jpeg[_position + 1] == 0xFF) _position++;
        if (_position + 2 > _jpeg.Length || _jpeg[_position] != 0xFF) return false;
        var start = _position;
        Marker = _jpeg[start + 1];
        if (Marker == EndOfImage)
        {
            Marker = 0;
            Part = _jpeg.Slice(start, 2);
            Content = default;
            _position = _jpeg.Length;
            return true;
        }
        if (start + 4 > _jpeg.Length) return false;
        var length = BinaryPrimitives.ReadUInt16BigEndian(_jpeg[(start + 2)..]);
        var end = start + 2 + length;
        if (length < 2 || end > _jpeg.Length) return false;
        Content = _jpeg[(start + 4)..end];
        if (Marker == StartOfScan) end = FindMarker(end);
        Part = _jpeg[start..end];
        _position = end;
        return true;
    }

    /// <summary>Among pixels, FF is followed by zero, or by the number of a restart.</summary>
    private readonly int FindMarker(int position)
    {
        for (; position + 1 < _jpeg.Length; position++)
            if (_jpeg[position] == 0xFF && _jpeg[position + 1] is not (0 or 0xFF or (>= 0xD0 and <= 0xD7))) return position;
        return _jpeg.Length;
    }
}
