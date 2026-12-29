using System.Text.Json;

namespace PrinterApp.Updates;

/// <summary>Reads the answer of GitHub about the latest release.</summary>
public static class ReleaseReader
{
    /// <summary>Added to the name of the package.</summary>
    public const string SignatureExtension = ".sig";

    /// <param name="productFileName">The package is named after it, with the version.</param>
    /// <returns>Null when this release holds nothing that this app can install.</returns>
    /// <exception cref="JsonException">This is not the description of a release.</exception>
    public static Release? Read(string json, string productFileName)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var release = document.RootElement;
            if (ReleaseVersion.Parse(release.GetProperty("tag_name").GetString())?.ToString() is not { } version) return null;

            var name = PackageName(productFileName, version);
            var files = release.GetProperty("assets").EnumerateArray().ToLookup(a => a.GetProperty("name").GetString());
            if (files[name].FirstOrDefault() is not { ValueKind: JsonValueKind.Object } package) return null;
            if (files[name + SignatureExtension].FirstOrDefault() is not { ValueKind: JsonValueKind.Object } signature) return null;
            var notes = release.TryGetProperty("body", out var body) ? body.GetString() : null;
            return new(version, name, AddressOf(package), package.GetProperty("size").GetInt64(), AddressOf(signature), ReleaseNotes.Parse(notes));
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new JsonException("This is not the description of a release.", ex);
        }
    }

    public static string PackageName(string productFileName, string version) => $"{productFileName}-{version}-win-x64-portable.zip";

    private static Uri AddressOf(JsonElement file) => new(file.GetProperty("browser_download_url").GetString()!, UriKind.Absolute);
}
