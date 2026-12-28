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

    /// <summary>The document is no longer open.</summary>
    public const string DocumentGone = "error.documentGone";
    public const string DocumentUnsupported = "error.documentUnsupported";
    public const string DocumentDamaged = "error.documentDamaged";
    public const string DocumentTooLarge = "error.documentTooLarge";
    public const string DocumentEmpty = "error.documentEmpty";
    /// <summary>The file cannot be reached or read.</summary>
    public const string DocumentUnreadable = "error.documentUnreadable";
    /// <summary>What was dropped is no file of this computer, such as a picture of a web page. Said by the interface itself.</summary>
    public const string DocumentNotOnDisk = "error.documentNotOnDisk";
    public const string WrongPassword = "error.wrongPassword";

    public const string PagesNotUnderstood = "error.pagesNotUnderstood";
    /// <summary>Parameter: count, the number of pages of the document.</summary>
    public const string NoSuchPage = "error.noSuchPage";
    public const string TooManyPages = "error.tooManyPages";
    /// <summary>The printer takes none of the formats the app writes.</summary>
    public const string NoPrintFormat = "error.noPrintFormat";
    public const string AlreadyPrinting = "error.alreadyPrinting";
    public const string PrinterBusy = "error.printerBusy";
    public const string PrinterNotAccepting = "error.printerNotAccepting";
    public const string PrintNotAllowed = "error.printNotAllowed";
    public const string PrintSettingsRefused = "error.printSettingsRefused";
    /// <summary>Any other refusal.</summary>
    public const string PrintRefused = "error.printRefused";

    public static IReadOnlyList<string> All { get; } =
    [
        Unexpected, UnknownCommand, InvalidRequest, Canceled, StorageFailed,
        AddressInvalid, NoAnswer, NameNotFound, NotAPrinter, CertificateRefused, PrinterGone, CannotIdentify,
        DocumentGone, DocumentUnsupported, DocumentDamaged, DocumentTooLarge, DocumentEmpty, DocumentUnreadable, DocumentNotOnDisk, WrongPassword,
        PagesNotUnderstood, NoSuchPage, TooManyPages, NoPrintFormat, AlreadyPrinting,
        PrinterBusy, PrinterNotAccepting, PrintNotAllowed, PrintSettingsRefused, PrintRefused,
    ];
}
