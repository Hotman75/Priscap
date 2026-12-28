namespace PrinterApp.Documents.Images;

/// <summary>
/// Only the last image used by the process keeps its pixels for sure. The others may lose theirs when memory
/// is needed, and decode them again: fifty open photos would take 5 GB.
/// </summary>
internal static class RecentImages
{
    private static RgbaImage? s_last;

    public static void Use(RgbaImage image) => Volatile.Write(ref s_last, image);

    public static void Forget(RgbaImage image) => Interlocked.CompareExchange(ref s_last, null, image);
}
