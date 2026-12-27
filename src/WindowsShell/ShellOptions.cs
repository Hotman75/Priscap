namespace PrinterApp.WindowsShell;

/// <param name="DataFolder">Folder given with <c>--data</c>, to keep a session apart from the usual one.</param>
internal sealed record ShellOptions(string? DataFolder)
{
    public static ShellOptions Parse(string[] arguments)
    {
        var index = Array.IndexOf(arguments, "--data");
        return new ShellOptions(index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null);
    }
}
