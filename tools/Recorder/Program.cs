using PrinterApp.Recorder;
using PrinterApp.Recorder.Privacy;
using PrinterApp.Recorder.Reading;

RecorderOptions options;
try
{
    options = RecorderOptions.Parse(args);
}
catch (ArgumentException ex)
{
    Console.Error.WriteLine($"{ex.Message}\n\n{RecorderOptions.Usage}");
    return 2;
}

try
{
    using var http = ReadOnlyGuard.CreateClient(options.Printer);
    var answers = await new PrinterReader(http, options.Printer).ReadAsync(options.OtherPaths, CancellationToken.None);
    if (answers.All(a => a.Status is null))
    {
        Console.Error.WriteLine("The printer does not answer. Nothing was written.");
        return 1;
    }
    var recording = Recording.Create(answers);
    recording.Write(options.Output);
    foreach (var (method, path, status, problem) in recording.Summary)
        Console.WriteLine($"{(status is { } code ? $"{code}" : "---")}  {method,-4}  {path}  {problem}");
    Console.WriteLine($"{recording.Files.Count} files written; {recording.Replaced} forms of private values replaced.");
    return 0;
}
catch (PrivateDataException ex)
{
    Console.Error.WriteLine($"{ex.Message} Nothing was written.");
    return 1;
}
catch (Exception ex) // its message could hold the address, or a part of an answer
{
    Console.Error.WriteLine($"The recording failed: {ex.GetType().Name}.");
    return 1;
}
