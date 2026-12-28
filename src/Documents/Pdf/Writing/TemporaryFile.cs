namespace PrinterApp.Documents.Pdf.Writing;

internal static class TemporaryFile
{
    /// <summary>Erased when it is closed, by the system itself if the app is stopped.</summary>
    public static FileStream Create() => new(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), new FileStreamOptions
    {
        Mode = FileMode.CreateNew,
        Access = FileAccess.ReadWrite,
        Share = FileShare.None,
        Options = FileOptions.DeleteOnClose,
    });
}
