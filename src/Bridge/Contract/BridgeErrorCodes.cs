namespace PrinterApp.Bridge.Contract;

/// <summary>Message keys. The interface turns them into sentences.</summary>
public static class BridgeErrorCodes
{
    public const string Unexpected = "error.unexpected";
    public const string UnknownCommand = "error.unknownCommand";
    public const string InvalidRequest = "error.invalidRequest";
    public const string Canceled = "error.canceled";
    public const string StorageFailed = "error.storageFailed";
    /// <summary>The text is not an address.</summary>
    public const string AddressInvalid = "error.addressInvalid";
    public const string NoAnswer = "error.noAnswer";
    public const string NameNotFound = "error.nameNotFound";
    public const string NotAPrinter = "error.notAPrinter";
    public const string CertificateRefused = "error.certificateRefused";
    /// <summary>The printer is no longer in the list.</summary>
    public const string PrinterGone = "error.printerGone";
    public const string CannotIdentify = "error.cannotIdentify";

    public static IReadOnlyList<string> All { get; } =
    [
        Unexpected, UnknownCommand, InvalidRequest, Canceled, StorageFailed,
        AddressInvalid, NoAnswer, NameNotFound, NotAPrinter, CertificateRefused, PrinterGone, CannotIdentify,
    ];
}
