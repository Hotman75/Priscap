using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>Short names for what the tests read in an answer.</summary>
internal static class IppAnswers
{
    public const int Pending = 3, Processing = 5, Stopped = 6, Canceled = 7, Aborted = 8, Completed = 9;

    public static IppStatus Status(this IppMessage answer) => (IppStatus)answer.Code;

    public static int JobId(this IppMessage answer) => answer.Group(IppTag.JobAttributes)["job-id"][0].AsInteger()!.Value;

    public static IppAttributes Unsupported(this IppMessage answer) => answer.Group(IppTag.UnsupportedAttributes);

    public static string[] Texts(this IppAttributes attributes, string name) => [.. attributes[name].Select(v => v.ToString())];

    public static IEnumerable<string> Names(this IppAttributes attributes) => attributes.Select(a => a.Name);

    public static IppAttributes With(this IppAttributes attributes, string name, IppValue value) => attributes.Add(name, value);
}
