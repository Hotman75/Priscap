using PrinterApp.Bridge.Contract;
using PrinterApp.Documents;

namespace PrinterApp.App.Documents;

internal static class DocumentFailures
{
    public static string CodeOf(DocumentError error) => error switch
    {
        DocumentError.UnsupportedFormat => BridgeErrorCodes.DocumentUnsupported,
        DocumentError.Damaged => BridgeErrorCodes.DocumentDamaged,
        DocumentError.TooLarge => BridgeErrorCodes.DocumentTooLarge,
        DocumentError.Empty => BridgeErrorCodes.DocumentEmpty,
        DocumentError.PasswordRequired or DocumentError.WrongPassword => BridgeErrorCodes.WrongPassword,
        _ => BridgeErrorCodes.DocumentUnreadable,
    };
}
