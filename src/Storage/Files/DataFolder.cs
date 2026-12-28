namespace PrinterApp.Storage.Files;

/// <summary>Where the app keeps its files.</summary>
public sealed class DataFolder
{
    /// <summary>When this file sits next to the program, everything stays next to the program.</summary>
    public const string PortableMarker = "portable.txt";

    public string Root { get; }

    /// <summary>The folder is next to the program, thus maybe on a drive that goes from one computer to another.</summary>
    public bool IsPortable { get; private init; }

    public DataFolder(string root)
    {
        Root = Path.GetFullPath(root);
        Directory.CreateDirectory(Root);
    }

    public string PathOf(string name) => Path.Combine(Root, name);

    /// <param name="chosen">Folder asked for on the command line, if any.</param>
    public static DataFolder Locate(string? chosen, string programFolder, string userFolder, string appFolderName)
    {
        if (chosen is not null) return new DataFolder(chosen);
        return File.Exists(Path.Combine(programFolder, PortableMarker))
            ? new DataFolder(Path.Combine(programFolder, "data")) { IsPortable = true }
            : new DataFolder(Path.Combine(userFolder, appFolderName));
    }
}
