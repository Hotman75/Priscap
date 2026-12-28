using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using PrinterApp.Recorder.Privacy;
using PrinterApp.Recorder.Reading;

namespace PrinterApp.Recorder;

/// <summary>Answers without anything private, ready to be written. They exist only in memory until then.</summary>
internal sealed partial class Recording
{
    private const string Index = "index.json", Attributes = "printer-attributes.ipp";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // so that the check sees the values as they are
    };

    private sealed record Entry(string Method, int Port, string Path, int? Status, string? File, string? Problem, Dictionary<string, string> Headers);

    private Recording(Dictionary<string, byte[]> files, int replaced, IReadOnlyList<(string, string, int?, string?)> summary) =>
        (Files, Replaced, Summary) = (files, replaced, summary);

    /// <summary>Name and content.</summary>
    public IReadOnlyDictionary<string, byte[]> Files { get; }

    /// <summary>How many forms of private values were looked for.</summary>
    public int Replaced { get; }

    /// <summary>What became of each request. The paths are anonymous too.</summary>
    public IReadOnlyList<(string Method, string Path, int? Status, string? Problem)> Summary { get; }

    /// <summary>An answer that could show something private is left out, with the reason; the others are kept.</summary>
    /// <exception cref="PrivateDataException">A private value would be left in the index.</exception>
    public static Recording Create(IReadOnlyList<Answer> answers)
    {
        var read = answers.Select(a => new RecordedAnswer(a)).ToList();
        var fields = read.SelectMany(a => a.Fields).ToList();
        var models = PrivateFinder.Models(fields);
        var values = new PrivateValues(PrivateFinder.Find([.. read.SelectMany(a => a.Texts), .. answers.Select(a => a.Path)], fields, models));
        var anonymizer = new Anonymizer(values);

        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<Entry>();
        foreach (var answer in read)
        {
            var source = answer.Source;
            var path = anonymizer.Clean(source.Path);
            string? file = null;
            if (answer.Clean(anonymizer, models) is { } content)
            {
                file = source.IsIpp ? Attributes : FileName(path);
                if (!files.TryAdd(file, content)) throw new InvalidOperationException("Two pages have the same file name.");
            }
            var headers = source.Headers.ToDictionary(h => h.Key, h => anonymizer.Clean(h.Value));
            entries.Add(new(source.Method, source.Port, path, source.Status, file, answer.Problem, headers));
        }
        files[Index] = JsonSerializer.SerializeToUtf8Bytes(entries, Json);
        PrivacyCheck.Require(anonymizer, [ByteText.FromBytes(files[Index]), .. files.Keys], [], models);
        return new(files, values.All.Count, [.. entries.Select(e => (e.Method, e.Path, e.Status, e.Problem))]);
    }

    [GeneratedRegex("[^A-Za-z0-9._-]+")]
    private static partial Regex NotInFileName();

    private static string FileName(string path)
    {
        var name = NotInFileName().Replace(path.Trim('/'), "-");
        return name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ? name : name + ".xml";
    }

    /// <summary>Into a new or empty folder: a recording never mixes with another one.</summary>
    public void Write(string folder)
    {
        Directory.CreateDirectory(folder);
        if (Directory.EnumerateFileSystemEntries(folder).Any()) throw new IOException("The output folder is not empty.");
        foreach (var (name, content) in Files) File.WriteAllBytes(Path.Combine(folder, name), content);
    }
}
