using PrinterApp.Ipp;
using PrinterApp.Ipp.Client;
using PrinterApp.Printing.Recipes;

namespace PrinterApp.Printing.Jobs;

/// <summary>Turns the refusals of a printer into errors the app knows.</summary>
internal static class Refusals
{
    public static void ThrowIfRefused(IppResponse answer)
    {
        if (!answer.IsSuccess) throw From(answer);
    }

    public static PrintException From(IppResponse answer) =>
        new(Error(answer.Status)) { Status = answer.Status, Settings = IgnoredSettings.Read(answer.Unsupported) };

    public static PrintException From(IppTransportException ex) => new(
        ex.Error is IppTransportError.CertificateRefused || ex.HttpStatus is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden
            ? PrintError.NotAllowed
            : ex.HttpStatus is System.Net.HttpStatusCode.ServiceUnavailable ? PrintError.Busy
            : ex.HttpStatus is not null ? PrintError.Refused
            : PrintError.Unreachable,
        ex);

    private static PrintError Error(IppStatus status) => status switch
    {
        IppStatus.Busy or IppStatus.TemporaryError or IppStatus.ServiceUnavailable => PrintError.Busy,
        IppStatus.NotAcceptingJobs => PrintError.NotAccepting,
        IppStatus.Forbidden or IppStatus.NotAuthenticated or IppStatus.NotAuthorized => PrintError.NotAllowed,
        IppStatus.DocumentFormatNotSupported => PrintError.FormatRefused,
        IppStatus.AttributesOrValuesNotSupported or IppStatus.ConflictingAttributes => PrintError.SettingsRefused,
        _ => PrintError.Refused,
    };
}
