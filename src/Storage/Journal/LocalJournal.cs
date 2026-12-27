using System.Globalization;

namespace PrinterApp.Storage.Journal;

/// <summary>A local log, one file per day, kept for a week. It never leaves the computer by itself.</summary>
public sealed class LocalJournal
{
    public const int DaysKept = 7;
    private const string DayFormat = "yyyy-MM-dd";

    private readonly string _folder;
    private readonly TimeProvider _clock;
    private readonly Lock _gate = new();
    private DateOnly _cleaned;

    public PrivacyFilter Privacy { get; } = new();

    public LocalJournal(string folder, TimeProvider? clock = null)
    {
        _folder = folder;
        _clock = clock ?? TimeProvider.System;
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Without a log the app still works.
            return;
        }
        RemoveOldFiles(_clock.GetLocalNow());
    }

    public void Information(string message) => Write("INFO", message);

    public void Failure(Exception error) => Failure(error.ToString());

    public void Failure(string details) => Write("FAIL", details);

    private void Write(string level, string message)
    {
        var now = _clock.GetLocalNow();
        var line = $"{now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} {level} {Privacy.Clean(message)}";
        lock (_gate)
        {
            // The app can stay open for days.
            if (DateOnly.FromDateTime(now.Date) != _cleaned) RemoveOldFiles(now);
            try
            {
                File.AppendAllText(FileOf(now), line + Environment.NewLine);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A full disk or a locked file must not stop the app.
            }
        }
    }

    private void RemoveOldFiles(DateTimeOffset now)
    {
        _cleaned = DateOnly.FromDateTime(now.Date);
        if (!Directory.Exists(_folder)) return;
        var oldest = _cleaned.AddDays(1 - DaysKept);
        foreach (var file in Directory.EnumerateFiles(_folder, "*.log"))
        {
            // Only the files this class named are removed.
            if (!DateOnly.TryParseExact(Path.GetFileNameWithoutExtension(file), DayFormat,
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) || day >= oldest) continue;
            try
            {
                File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Tried again at the next start.
            }
        }
    }

    private string FileOf(DateTimeOffset day) =>
        Path.Combine(_folder, day.ToString(DayFormat, CultureInfo.InvariantCulture) + ".log");
}
