using System.Text.Json;
using System.Text.Json.Serialization;

namespace PrinterApp.Storage.Files;

/// <summary>
/// How files are read. More tolerant than the bridge: a file written before a choice existed
/// stays readable, and that choice takes its zero value, which must therefore be its default.
/// </summary>
internal static class StorageJson
{
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
