using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace PrinterApp.WindowsShell.Web;

/// <summary>Reads the message by which the page hands over the files dropped on it: only the app learns their paths.</summary>
internal static class DroppedFilesReader
{
    /// <returns>False for any other message.</returns>
    public static bool TryRead(CoreWebView2WebMessageReceivedEventArgs message, out string token, out IReadOnlyList<string> paths)
    {
        (token, paths) = ("", []);
        // Ordinary messages carry no object.
        if (message.AdditionalObjects is not { Count: > 0 } objects) return false;
        using var json = JsonDocument.Parse(message.WebMessageAsJson);
        if (json.RootElement.ValueKind != JsonValueKind.Object
            || !json.RootElement.TryGetProperty("kind", out var kind) || !kind.ValueEquals("files")
            || !json.RootElement.TryGetProperty("token", out var given) || given.ValueKind != JsonValueKind.String) return false;
        token = given.GetString()!;
        paths = [.. objects.OfType<CoreWebView2File>().Select(f => f.Path).Where(p => p.Length > 0)];
        return true;
    }
}
