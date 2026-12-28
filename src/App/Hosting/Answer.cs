using PrinterApp.Bridge.Contract;

namespace PrinterApp.App.Hosting;

internal static class Answer
{
    /// <summary>For a command that has nothing to say.</summary>
    public static Task<Nothing> Done(Action work)
    {
        work();
        return Task.FromResult(new Nothing());
    }
}
