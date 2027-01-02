namespace PrinterApp.Bridge.Contract;

/// <summary>Everything that crosses the bridge between the core and the interface.</summary>
public static class BridgeContract
{
    public static readonly Command<Nothing, AppInfo> AppInfo = new("app.info");
    public static readonly Command<InterfaceFailure, Nothing> ReportFailure = new("app.reportFailure");
    public static readonly Command<Nothing, AppSettings> ReadSettings = new("settings.read");
    public static readonly Command<AppSettings, AppSettings> SaveSettings = new("settings.save");

    public static readonly Command<Nothing, PrinterList> ReadPrinters = new("printers.read");
    public static readonly Command<PrinterReference, Nothing> SelectPrinter = new("printers.select");
    public static readonly Command<PrinterReference, Nothing> RefreshPrinter = new("printers.refresh");
    /// <summary>Asks again what the printer can do.</summary>
    public static readonly Command<PrinterReference, Nothing> ExaminePrinter = new("printers.examine");
    /// <summary>Makes the printer ring or blink.</summary>
    public static readonly Command<PrinterReference, Nothing> IdentifyPrinter = new("printers.identify");
    /// <summary>Tells the printer to go on with a cartridge that is almost empty, when it waits for that.</summary>
    public static readonly Command<PrinterReference, Nothing> ContinuePrinter = new("printers.continue");
    public static readonly Command<PrinterRenaming, Nothing> RenamePrinter = new("printers.rename");
    public static readonly Command<PrinterReference, Nothing> RemovePrinter = new("printers.remove");

    /// <summary>How the printer itself is set. Nothing is changed.</summary>
    public static readonly Command<PrinterReference, PrinterSettingList> ReadPrinterSettings = new("printers.settings");
    /// <summary>Sets after how long the printer goes to sleep, then reads it again.</summary>
    public static readonly Command<SleepChoice, SettingChange> SetPrinterSleep = new("printers.setSleep");
    /// <summary>Sets how loud the keys of the printer are, then reads it again.</summary>
    public static readonly Command<KeySoundChoice, KeySoundChange> SetPrinterKeySound = new("printers.setKeySound");
    /// <summary>Sets the language of the screen of the printer, then reads it again.</summary>
    public static readonly Command<ScreenLanguageChoice, ScreenLanguageChange> SetPrinterScreenLanguage = new("printers.setScreenLanguage");

    /// <summary>Asks the printer how much of its ink went to cleaning.</summary>
    public static readonly Command<PrinterReference, InkUse> ReadInkUse = new("printers.inkUse");
    /// <summary>The user knows that the printer has not printed for long.</summary>
    public static readonly Command<PrinterReference, Nothing> MarkPauseRead = new("printers.markPauseRead");

    public static readonly Command<PauseReminder, Nothing> RemindOfPauses = new("printers.remindOfPauses");
    /// <summary>What was sent to the printer to change something in it. The printer is not asked.</summary>
    public static readonly Command<PrinterReference, SentActions> ReadSent = new("printers.sent");
    /// <summary>The ink of the last prints, from what was already read: the printer is not asked.</summary>
    public static readonly Command<PrinterReference, InkOfPrints> ReadInkOfPrints = new("printers.inkOfPrints");
    /// <summary>What to buy for the cartridges that are almost empty. The printer may be asked.</summary>
    public static readonly Command<PrinterReference, SupplyReferences> ReadSupplyReferences = new("printers.supplyReferences");
    /// <summary>What to ask for in a shop for each cartridge. The printer may be asked.</summary>
    public static readonly Command<PrinterReference, BuyingGuide> ReadBuyingGuide = new("printers.buyingGuide");
    /// <summary>The references that the user read on the cartridges.</summary>
    public static readonly Command<ReferencesNoted, Nothing> NoteReferences = new("printers.noteReferences");

    /// <summary>What may be left in the cartridges that the user refills.</summary>
    public static readonly Command<PrinterReference, RefillGuide> ReadRefills = new("printers.refills");

    /// <summary>Only those that were refilled and are almost empty. The printer is not asked when there is none to follow.</summary>
    public static readonly Command<PrinterReference, RefillGuide> ReadEndingRefills = new("printers.endingRefills");

    public static readonly Command<RefillNoted, Nothing> NoteRefill = new("printers.noteRefill");

    public static readonly Command<PrinterReference, UpkeepState> ReadUpkeep = new("upkeep.read");

    /// <summary>Notes the levels before the user starts a cleaning on the printer. Sends nothing to it.</summary>
    public static readonly Command<PrinterReference, UpkeepState> BeginCleaning = new("upkeep.beginCleaning");

    /// <summary>The user says that the cleaning is over.</summary>
    public static readonly Command<PrinterReference, CleaningResult> EndCleaning = new("upkeep.endCleaning");
    public static readonly Command<PrinterReference, UpkeepState> AbandonCleaning = new("upkeep.abandonCleaning");
    public static readonly Command<UpkeepReminder, UpkeepState> RemindOfUpkeep = new("upkeep.remind");

    /// <summary>Starts a print, followed like any other.</summary>
    public static readonly Command<TestPageOrder, PrintAnswer> PrintTestPage = new("upkeep.testPage");
    /// <summary>Opens the page of the maker in the browser. Nothing of the printer is sent there.</summary>
    public static readonly Command<PrinterReference, Nothing> OpenMakerSite = new("printers.openMakerSite");
    /// <summary>What a page costs, from the levels seen until now: the printer is not asked.</summary>
    public static readonly Command<PrinterReference, PageCosts> ReadPageCosts = new("printers.pageCosts");
    public static readonly Command<CartridgePricing, PageCosts> SetCartridgePrice = new("printers.setCartridgePrice");
    /// <summary>The cartridges that followed one another, from the levels seen until now: the printer is not asked.</summary>
    public static readonly Command<PrinterReference, CartridgeLog> ReadCartridgeLog = new("printers.cartridgeLog");
    public static readonly Command<StayPricing, CartridgeLog> SetStayPrice = new("printers.setStayPrice");
    /// <summary>What the cartridges cost each month next to what else is sold: nothing is asked to anyone.</summary>
    public static readonly Command<PrinterReference, CostComparison> ReadCostComparison = new("printers.costComparison");
    public static readonly Command<OffersToCompare, CostComparison> SetCostOffers = new("printers.setCostOffers");
    public static readonly Command<PrinterReference, PrinterReference> AddFoundPrinter = new("printers.addFound");
    public static readonly Command<TypedAddress, PrinterReference> AddPrinterAt = new("printers.addAt");
    public static readonly Command<SearchRequest, Nothing> StartSearch = new("search.start");
    public static readonly Command<Nothing, Nothing> StopSearch = new("search.stop");
    public static readonly Command<Nothing, SearchProgress> ReadSearch = new("search.read");

    /// <summary>Lets the user pick a file in the dialog of the system.</summary>
    public static readonly Command<Nothing, DocumentChoice> ChooseDocument = new("documents.choose");
    public static readonly Command<DroppedFiles, DocumentChoice> OpenDropped = new("documents.openDropped");
    public static readonly Command<DocumentPassword, DocumentChoice> UnlockDocument = new("documents.unlock");
    /// <summary>Makes a new document out of several, to print them in one go. They stay open by themselves.</summary>
    public static readonly Command<DocumentGroup, OpenedDocument> JoinDocuments = new("documents.join");
    public static readonly Command<DocumentReference, Nothing> CloseDocument = new("documents.close");

    public static readonly Command<PrinterReference, PrintOffer> ReadPrintOffer = new("print.offer");
    public static readonly Command<PrintRequest, PrintPreview> PreviewPrint = new("print.preview");
    public static readonly Command<InkGainRequest, InkGainAnswer> ReadInkGain = new("print.inkGain");
    /// <summary>Checks the printer, then prints. Answers without printing when the user has something to decide.</summary>
    public static readonly Command<PrintOrder, PrintAnswer> StartPrint = new("print.start");
    public static readonly Command<Nothing, Nothing> CancelPrint = new("print.cancel");
    public static readonly Command<Nothing, PrintActivity> ReadPrint = new("print.read");
    /// <summary>Forgets a job that has ended.</summary>
    public static readonly Command<Nothing, Nothing> DismissPrint = new("print.dismiss");

    public static readonly Command<PrinterReference, ScanOffer> ReadScanOffer = new("scan.offer");
    public static readonly Command<PrinterReference, ScanFeeder> ReadFeeder = new("scan.feeder");
    public static readonly Command<ScanOrder, Nothing> StartScan = new("scan.start");
    /// <summary>The pages already read stay.</summary>
    public static readonly Command<Nothing, Nothing> StopScan = new("scan.stop");
    public static readonly Command<Nothing, ScanActivity> ReadScan = new("scan.read");
    /// <summary>Forgets a scan that has ended. Its pages stay.</summary>
    public static readonly Command<DeskReference, Nothing> DismissScan = new("scan.dismiss");

    public static readonly Command<DeskReference, DeskState> ReadPages = new("pages.read");
    public static readonly Command<PageTurn, Nothing> TurnPages = new("pages.turn");
    public static readonly Command<PageCrop, Nothing> CropPages = new("pages.crop");
    public static readonly Command<PageSet, Nothing> DeletePages = new("pages.delete");
    public static readonly Command<PageMove, Nothing> MovePages = new("pages.move");
    public static readonly Command<DeskReference, Nothing> UndoPages = new("pages.undo");
    public static readonly Command<DeskReference, Nothing> RedoPages = new("pages.redo");
    /// <summary>Empties the desk. Pages that were not saved are lost.</summary>
    public static readonly Command<DeskReference, Nothing> ClosePages = new("pages.close");
    /// <summary>Puts the pages of an open document on the desk of the prints, to correct them. Its file is not touched.</summary>
    public static readonly Command<DocumentReference, DeskState> TakeDocument = new("pages.takeDocument");
    /// <summary>Opens the pages, as they are now, as a document to print.</summary>
    public static readonly Command<DeskReference, OpenedDocument> PagesToPrint = new("pages.toPrint");
    /// <summary>The size that the file would have.</summary>
    public static readonly Command<SaveOrder, SaveMeasure> MeasurePages = new("pages.measure");
    /// <summary>What the text of a searchable PDF would be read in.</summary>
    public static readonly Command<Nothing, TextLanguages> ReadTextLanguages = new("pages.textLanguages");
    /// <summary>The words of a page, to be corrected.</summary>
    public static readonly Command<PageReference, PageWords> ReadWords = new("pages.words");
    public static readonly Command<WordChange, WordChanged> CorrectWord = new("pages.correct");
    public static readonly Command<SaveOrder, SavedDocument> SavePages = new("pages.save");
    /// <summary>Shows the last file saved in its folder.</summary>
    public static readonly Command<Nothing, Nothing> ShowSaved = new("pages.showSaved");

    public static readonly Command<Nothing, SaveFolder> ReadSaveFolder = new("saveFolder.read");
    /// <summary>Lets the user pick a folder in the dialog of the system.</summary>
    public static readonly Command<Nothing, SaveFolder> ChooseSaveFolder = new("saveFolder.choose");

    public static readonly Command<Nothing, UnfinishedScans> ReadUnfinished = new("unfinished.read");
    public static readonly Command<UnfinishedReference, Nothing> ResumeUnfinished = new("unfinished.resume");
    public static readonly Command<UnfinishedReference, Nothing> DiscardUnfinished = new("unfinished.discard");

    public static readonly Command<Nothing, UpdateState> ReadUpdates = new("updates.read");
    /// <summary>Looks for a new version now.</summary>
    public static readonly Command<Nothing, Nothing> CheckUpdates = new("updates.check");
    public static readonly Command<Nothing, Nothing> PostponeUpdate = new("updates.postpone");
    /// <summary>Downloads the new version. The app then closes and opens again by itself.</summary>
    public static readonly Command<Nothing, Nothing> InstallUpdate = new("updates.install");
    public static readonly Command<Nothing, Nothing> CancelUpdate = new("updates.cancel");
    /// <summary>Forgets how the last update ended.</summary>
    public static readonly Command<Nothing, Nothing> DismissUpdateResult = new("updates.dismiss");

    /// <summary>Shows the page the printer makes itself, over the interface.</summary>
    public static readonly Command<OpenDevicePageRequest, DevicePageState> OpenDevicePage = new("devicePage.open");
    public static readonly Command<DevicePagePlace, Nothing> PlaceDevicePage = new("devicePage.place");
    /// <summary>Accepts the certificate of the page, for this printer.</summary>
    public static readonly Command<TrustDevicePageRequest, Nothing> TrustDevicePage = new("devicePage.trust");
    public static readonly Command<DevicePageVisit, Nothing> CloseDevicePage = new("devicePage.close");

    /// <summary>Shows a code for a phone to send files and take scans. A new one each time.</summary>
    public static readonly Command<PhoneVisit, PhoneState> OpenPhone = new("phone.open");
    /// <summary>The code stops working. The files already received stay.</summary>
    public static readonly Command<PhoneVisit, Nothing> ClosePhone = new("phone.close");
    public static readonly Command<ReceivedFileReference, Nothing> RemoveReceived = new("phone.remove");
    /// <summary>Hands over what the phone sent, for the interface to open it.</summary>
    public static readonly Command<TakeReceivedRequest, TakenFiles> TakeReceived = new("phone.take");
    /// <summary>Opens the settings of the system where the user can call the network private.</summary>
    public static readonly Command<Nothing, Nothing> OpenNetworkSettings = new("phone.networkSettings");

    /// <summary>Checks one thing that may prevent printing. Changes nothing.</summary>
    public static readonly Command<TroubleCheck, TroubleFinding> CheckTrouble = new("trouble.check");
    /// <summary>Repairs what was found, if it is still so.</summary>
    public static readonly Command<TroubleRepair, TroubleRepairResult> RepairTrouble = new("trouble.repair");
    /// <summary>Puts back what a repair changed. A deleted document does not come back.</summary>
    public static readonly Command<TroubleRepair, TroubleRepairResult> UndoRepair = new("trouble.undo");
    /// <summary>Opens a report in the browser, for the user to read and publish.</summary>
    public static readonly Command<TroubleReport, Nothing> ReportTrouble = new("trouble.report");

    public static readonly Event<AppSettings> SettingsChanged = new("settings.changed");
    public static readonly Event<PrinterList> PrintersChanged = new("printers.changed");
    /// <summary>The printer had moved to another address.</summary>
    public static readonly Event<PrinterReference> PrinterFoundAgain = new("printers.foundAgain");
    /// <summary>What the pages of a printer cost is to be read again.</summary>
    public static readonly Event<PrinterReference> PageCostsChanged = new("printers.pageCostsChanged");
    public static readonly Event<SearchProgress> SearchChanged = new("search.changed");
    public static readonly Event<PrintActivity> PrintChanged = new("print.changed");
    public static readonly Event<ScanActivity> ScanChanged = new("scan.changed");
    public static readonly Event<DeskState> PagesChanged = new("pages.changed");
    public static readonly Event<UpdateState> UpdatesChanged = new("updates.changed");
    public static readonly Event<PhoneState> PhoneChanged = new("phone.changed");
    public static readonly Event<DevicePageState> DevicePageChanged = new("devicePage.changed");

    public static IReadOnlyList<CommandDescriptor> Commands { get; } =
    [
        AppInfo, ReportFailure, ReadSettings, SaveSettings,
        ReadPrinters, SelectPrinter, RefreshPrinter, ExaminePrinter, IdentifyPrinter, ContinuePrinter, RenamePrinter, RemovePrinter, AddFoundPrinter, AddPrinterAt,
        ReadSent, ReadPrinterSettings, SetPrinterSleep, SetPrinterKeySound, SetPrinterScreenLanguage, ReadInkUse, ReadInkOfPrints, MarkPauseRead, RemindOfPauses, ReadSupplyReferences, ReadBuyingGuide, NoteReferences, OpenMakerSite, ReadRefills, ReadEndingRefills, NoteRefill, ReadPageCosts, SetCartridgePrice,
        ReadCartridgeLog, SetStayPrice, ReadCostComparison, SetCostOffers,
        ReadUpkeep, BeginCleaning, EndCleaning, AbandonCleaning, RemindOfUpkeep, PrintTestPage,
        StartSearch, StopSearch, ReadSearch,
        ChooseDocument, OpenDropped, UnlockDocument, JoinDocuments, CloseDocument,
        ReadPrintOffer, PreviewPrint, ReadInkGain, StartPrint, CancelPrint, ReadPrint, DismissPrint,
        ReadScanOffer, ReadFeeder, StartScan, StopScan, ReadScan, DismissScan,
        ReadPages, TurnPages, CropPages, DeletePages, MovePages, UndoPages, RedoPages, ClosePages, TakeDocument, PagesToPrint, MeasurePages, ReadTextLanguages, ReadWords, CorrectWord, SavePages, ShowSaved,
        ReadSaveFolder, ChooseSaveFolder, ReadUnfinished, ResumeUnfinished, DiscardUnfinished,
        ReadUpdates, CheckUpdates, PostponeUpdate, InstallUpdate, CancelUpdate, DismissUpdateResult,
        OpenDevicePage, PlaceDevicePage, TrustDevicePage, CloseDevicePage,
        OpenPhone, ClosePhone, RemoveReceived, TakeReceived, OpenNetworkSettings,
        CheckTrouble, RepairTrouble, UndoRepair, ReportTrouble,
    ];

    public static IReadOnlyList<EventDescriptor> Events { get; } = [SettingsChanged, PrintersChanged, PrinterFoundAgain, PageCostsChanged, SearchChanged, PrintChanged, ScanChanged, PagesChanged, UpdatesChanged, PhoneChanged, DevicePageChanged];
}
