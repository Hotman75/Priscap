using System.Text.Json;

namespace PrinterApp.Storage.Files;

/// <summary>
/// A readable JSON file that carries its format version. Written in one step, so a power cut leaves
/// either the old content or the new one. A file that could not be read is set aside, never overwritten.
/// </summary>
/// <param name="version">To raise only when an older file can no longer be read as it is.</param>
/// <param name="report">Told why a file that exists could not be read.</param>
public sealed class VersionedJsonFile<T>(string path, int version, Action<Exception> report) where T : class
{
    private sealed record Envelope(int Version, T Data);

    private readonly Lock _gate = new();

    /// <summary>True when there is a content that the last reading could not get: reading again may work.</summary>
    public bool IsUnread { get; private set; }

    /// <returns>The content, or null when there is none that can be read.</returns>
    public T? Read()
    {
        lock (_gate)
        {
            IsUnread = false;
            try
            {
                return Parse(File.ReadAllText(path));
            }
            catch (FileNotFoundException)
            {
                // The first start. A folder that is out of reach is another matter: see below.
            }
            catch (JsonException ex)
            {
                report(ex);
                TrySetAside();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Locked by another program, or not allowed: the file itself may be fine, so it stays in place.
                IsUnread = true;
                report(ex);
            }
            return null;
        }
    }

    public void Write(T data)
    {
        lock (_gate)
        {
            if (IsUnread) SetAside();
            var temporary = path + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write))
            {
                JsonSerializer.Serialize(stream, new Envelope(version, data), StorageJson.Options);
                stream.Flush(flushToDisk: true);
            }
            Replace(temporary);
        }
    }

    /// <summary>An antivirus or a backup may hold the file for a moment.</summary>
    private void Replace(string temporary)
    {
        for (var tries = 1; ; tries++)
        {
            try
            {
                File.Move(temporary, path, overwrite: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && tries < 5)
            {
                Thread.Sleep(20 * tries);
            }
        }
    }

    private T Parse(string text)
    {
        var envelope = JsonSerializer.Deserialize<Envelope>(text, StorageJson.Options);
        if (envelope?.Version != version) throw new JsonException($"Unknown format version: {envelope?.Version}.");
        return envelope.Data ?? throw new JsonException("The file holds no data.");
    }

    private void TrySetAside()
    {
        try
        {
            SetAside();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            IsUnread = true;
            report(ex);
        }
    }

    private void SetAside()
    {
        var target = $"{path}.unreadable";
        for (var n = 2; File.Exists(target); n++) target = $"{path}.unreadable-{n}";
        if (File.Exists(path)) File.Move(path, target);
        IsUnread = false;
    }
}
