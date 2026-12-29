namespace PrinterApp.Updates;

/// <summary>Compares the versions of the app: three numbers, such as 0.2.0.</summary>
public static class ReleaseVersion
{
    /// <param name="text">Such as "0.2.0", or "v0.2.0" as a release is tagged.</param>
    /// <returns>Null for anything else: a trial version is never offered.</returns>
    public static Version? Parse(string? text) =>
        Version.TryParse(text?.StartsWith('v') == true ? text[1..] : text, out var version) && version is { Build: >= 0, Revision: < 0 } ? version : null;

    /// <returns>False when one of them is not understood.</returns>
    public static bool IsNewer(string candidate, string current) =>
        Parse(candidate) is { } next && Parse(current) is { } now && next > now;
}
