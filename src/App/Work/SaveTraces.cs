using System.Text.RegularExpressions;

namespace PrinterApp.App.Work;

/// <summary>Remembers the unfinished files put in the folder of the user, so that a forced stop leaves none there for good.</summary>
internal sealed partial class SaveTraces(string root)
{
    public static string NewPart() => $"~{Guid.NewGuid():N}.tmp";

    /// <summary>To call before the file is created. Saving matters more: it goes on without a trace.</summary>
    public void Note(string part)
    {
        try
        {
            Directory.CreateDirectory(root);
            File.WriteAllText(TraceOf(part), part);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    public void Forget(string part)
    {
        try
        {
            File.Delete(TraceOf(part));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Read again at the next start, for a file that is not there any more.
        }
    }

    /// <summary>What the last run of the app left. To call before anything is saved.</summary>
    public IReadOnlyList<string> FindLeft() => Directory.Exists(root) ? Directory.GetFiles(root) : [];

    /// <param name="left">From <see cref="FindLeft"/>.</param>
    /// <param name="report">Told of each file that could not be removed. The others are.</param>
    public static void Clean(IReadOnlyList<string> left, Action<Exception> report)
    {
        foreach (var trace in left)
        {
            try
            {
                Clean(trace);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                report(ex);
            }
        }
    }

    private static void Clean(string trace)
    {
        var part = File.ReadAllText(trace);
        // Only ever a file that this app has named, whatever the trace says.
        var isOurs = PartName().IsMatch(Path.GetFileName(part)) && Path.GetFileName(part) == Path.GetFileName(trace);
        // A drive that is unplugged comes back one day.
        if (isOurs && !Directory.Exists(Path.GetDirectoryName(part))) return;
        if (isOurs) File.Delete(part);
        File.Delete(trace);
    }

    private string TraceOf(string part) => Path.Combine(root, Path.GetFileName(part));

    [GeneratedRegex(@"^~[0-9a-f]{32}\.tmp$")]
    private static partial Regex PartName();
}
