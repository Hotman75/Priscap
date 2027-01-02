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
    /// <summary>It still waits for somebody to confirm on its own screen.</summary>
    public const string CannotContinue = "error.cannotContinue";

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
    /// <summary>The system cannot read this kind of picture on this computer.</summary>
    public const string PictureNotRead = "error.pictureNotRead";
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

    public const string AlreadyScanning = "error.alreadyScanning";
    /// <summary>The printer has no scanner that the app can reach.</summary>
    public const string NoScanner = "error.noScanner";
    /// <summary>The scanner lacks this source, or offers nothing the app can read.</summary>
    public const string ScanNotPossible = "error.scanNotPossible";
    /// <summary>The pages are no longer there.</summary>
    public const string PagesGone = "error.pagesGone";
    /// <summary>The page is no longer as it was when its words were read.</summary>
    public const string PageChanged = "error.pageChanged";
    /// <summary>The folder to save in is gone, or cannot be written to.</summary>
    public const string FolderUnavailable = "error.folderUnavailable";
    public const string DiskFull = "error.diskFull";
    /// <summary>This computer reads no text, or failed to.</summary>
    public const string TextNotRead = "error.textNotRead";
    /// <summary>The pages were read, and nothing is written on them.</summary>
    public const string NoTextFound = "error.noTextFound";
    public const string WordNotCorrected = "error.wordNotCorrected";
    /// <summary>One TIFF file cannot hold all of the pages.</summary>
    public const string TiffTooLarge = "error.tiffTooLarge";

    public const string BrowserNotOpened = "error.browserNotOpened";
    public const string SiteNotOpened = "error.siteNotOpened";
    public const string SettingsNotOpened = "error.settingsNotOpened";

    public static IReadOnlyList<string> All { get; } =
    [
        Unexpected, UnknownCommand, InvalidRequest, Canceled, StorageFailed,
        AddressInvalid, NoAnswer, NameNotFound, NotAPrinter, CertificateRefused, PrinterGone, CannotIdentify, CannotContinue,
        DocumentGone, DocumentUnsupported, DocumentDamaged, DocumentTooLarge, DocumentEmpty, DocumentUnreadable, DocumentNotOnDisk, PictureNotRead, WrongPassword,
        PagesNotUnderstood, NoSuchPage, TooManyPages, NoPrintFormat, AlreadyPrinting,
        PrinterBusy, PrinterNotAccepting, PrintNotAllowed, PrintSettingsRefused, PrintRefused,
        AlreadyScanning, NoScanner, ScanNotPossible, PagesGone, PageChanged, FolderUnavailable, DiskFull, TextNotRead, NoTextFound, WordNotCorrected, TiffTooLarge,
        BrowserNotOpened, SiteNotOpened, SettingsNotOpened,
    ];
}
