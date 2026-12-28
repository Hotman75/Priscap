namespace PrinterApp.Documents.Images.Metadata;

/// <summary>Reads small parts of a file, which may stop anywhere or lie about its own lengths.</summary>
internal static class BlockReader
{
    /// <summary>No format needs more to reach its metadata; it ends a file made of a million empty blocks.</summary>
    public const int MaximumBlocks = 4096;

    /// <summary>What a JPEG segment can hold, and far more than useful Exif data.</summary>
    public const int MaximumLength = 64 * 1024;

    /// <returns>Null when the file ends before.</returns>
    public static byte[]? ReadAt(Stream content, long position, int length)
    {
        if (position < 0 || length < 0 || position + length > content.Length) return null;
        content.Position = position;
        var block = new byte[length];
        return content.ReadAtLeast(block, length, throwOnEndOfStream: false) == length ? block : null;
    }
}
