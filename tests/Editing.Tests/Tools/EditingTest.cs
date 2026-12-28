using PrinterApp.Documents;
using PrinterApp.Documents.Tests.Tools;
using PrinterApp.Tests;

namespace PrinterApp.Editing.Tests.Tools;

public abstract class EditingTest : IDisposable
{
    internal TemporaryFolder Folder { get; } = new();

    internal ManualTime Time { get; } = new();

    internal List<Exception> Reported { get; } = [];

    internal static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>As the app at its next start.</summary>
    internal WorkStore Store() => new(Folder["work"], Time, Reported.Add);

    internal string[] FilesLeft() => Directory.Exists(Folder["work"]) ? Directory.GetFileSystemEntries(Folder["work"], "*", SearchOption.AllDirectories) : [];

    /// <summary>A document of so many scanned pages, with 1, 2, 3… for identifiers.</summary>
    internal WorkingDocument Scan(int pages)
    {
        var document = Store().Create("Scan");
        for (var n = 1; n <= pages; n++) Add(document, n);
        return document;
    }

    internal static void Add(WorkingDocument document, int number, int? at = null) =>
        document.Add(new MemoryStream(Samples.Page(number)), at, cancellation: Token);

    internal static int[] Ids(WorkingDocument document) => [.. document.Pages.Select(p => p.Id)];

    internal static HashSet<int> Set(params int[] ids) => [.. ids];

    /// <summary>The colors in the four corners, 20 points inside: top left, top right, bottom left, bottom right.</summary>
    internal static string Corners(IOpenDocument document, int page = 0)
    {
        var image = document.Draw(page, 72);
        var (right, bottom) = (image.Width - 20, image.Height - 20);
        return string.Concat(Name(20, 20), Name(right, 20), Name(20, bottom), Name(right, bottom));

        char Name(int x, int y) => image.At(x, y) switch
        {
            ( > 200, < 60, < 60) => 'R',
            ( < 60, > 200, < 60) => 'G',
            ( < 60, < 60, > 200) => 'B',
            ( > 200, > 200, > 200) => 'W',
            _ => 'k',
        };
    }

    public void Dispose()
    {
        Folder.Dispose();
        GC.SuppressFinalize(this);
    }

    internal sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
