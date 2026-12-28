namespace PrinterApp.Recorder.Privacy;

/// <summary>
/// XML elements and attributes that never tell anything about an owner. A page with an unknown one is
/// not written: look at what the printer puts in it, then add it here or to <see cref="PrivateFields"/>.
/// </summary>
internal static class PublicFields
{
    /// <summary>One word chosen by the maker of the printer, a number or a path.</summary>
    public static readonly IReadOnlySet<string> Words = new HashSet<string>
    {
        "AccessOption", "Accuracy", "AdfImages", "AdfOption", "AdfState", "AdminDisabled", "AdminURI", "Age",
        "AlertDetailsConsumableTypeEnum", "AlertDetailsCopyJobError", "AlertDetailsDoorCoverLocation", "AlertDetailsInputBin",
        "AlertDetailsJamClearAccessLocation", "AlertDetailsJamLocation", "AlertDetailsMarkerColor", "AlertDetailsMarkerLocation",
        "AlertDetailsMediaSize", "AlertDetailsMediaType", "AlertDetailsSubscriptionError", "AlertDetailsUserAction", "AlertPriority",
        "AlignmentMode", "AntiTheftMode", "AuthenticationMode", "AutoOffTime", "AutoSendData", "AutomaticCheck", "AutomaticUpdate",
        "AvailableMemory", "Base", "BasicPrintModeSetting", "BeaconState", "BetterImpressions", "BinaryRendering", "BitsPerPixel", "BlankPageDetection", "Blue",
        "BorderlessPrinting", "Brand", "ButtonPressCount", "ButtonPressOptions", "CartridgeChipInfo", "CcdChannel", "CertificationName",
        "CertificationVersion", "Channel", "ClearableUrl", "CloudPrintImpressions", "ColorBitsPerPixel", "ColorImpressions", "ColorMode", "ColorSpace",
        "ColorSpaces", "CommunicationMode", "ComponentOrigin", "ConsumableAcceptibilitySegmentClass", "ConsumableAcceptibilitySubBrand",
        "ConsumableAcceptibilityUpgradability", "ConsumableContentType", "ConsumableFamilyName", "ConsumableKeyingDescriptor",
        "ConsumableLabelCode", "ConsumableLevelMessagingStyle", "ConsumableLowUseAlgorithm", "ConsumablePercentageLevelRemaining",
        "ConsumableRawPercentageLevelRemaining", "ConsumableReplaceabilityType", "ConsumableSelectibilityNumber",
        "ConsumableSlotDirection", "ConsumableState", "ConsumableStateAction", "ConsumableStation", "ConsumableTypeEnum",
        "ContentRegionUnits", "ContentType", "Contrast", "CopySides", "CounterfeitRefilledCount", "CountryAndRegionName",
        "CumulativeConsumableCount", "DHCPv4FQDN", "DHCPv6", "DNSSDPrintPreferredService", "Date", "DateFormat", "DefaultAction",
        "DefaultCollation", "DefaultCopyQuality", "DefaultCourier", "DefaultInputSource", "DefaultInputTray", "DefaultMarginOff",
        "DefaultOptimize", "DefaultOutputBin", "DefaultOutputType", "DefaultPDLInterpreterOrientation", "DefaultPrintCopies",
        "DefaultReduceEnlarge", "DefaultSetting", "DefaultValue", "Detachable", "DeviceConnectivityPortType", "DeviceLanguage",
        "DeviceWebServicesURI", "DigitalStorageTypeEnum", "DirectPrint", "Display", "DisplayType", "DocumentFormat", "DocumentFormatExt",
        "DraftImpressions", "DriverType", "DuplexSheets", "DuplexUnit", "EWSAccessCount", "EmailService", "EnableDisable",
        "EncryptionType", "ErrorCode", "FailedAttemptsRemaining", "Fax", "FeedDirection", "FeederCapacity", "FeederType", "FlatbedImages",
        "GenuineRefilledCount", "GetCommunityNameConfig", "Green", "HPOutputBin", "Height", "IK", "IPPSupport", "IconURI",
        "ImagesCompleted", "ImagesReceivedFromPC", "ImagesSentToPC", "ImagesToTransfer", "InputBin", "InputSource", "InputTray",
        "InputTrayLocation", "Intent", "IoMgmtResourceType", "IsConnected", "IsCurrentRequestInterface", "IsRefilled", "IsSETUP",
        "IsSubscription", "JamEvents", "JamRecovery", "JobCategory", "JobCount", "JobDuration", "JobSource", "JobState", "JobStateReason",
        "JobType", "JobUri", "JobUrl", "JobUuid", "KeyPressVolume", "LLMNR", "Language", "Latitude", "Longitude", "MDNSSupport",
        "ManifestURI", "Manufacturer", "MarkerColor", "MarkingAgentCount", "MarkingAgentCountType", "MarkingAgentSubscriptionLevel",
        "Max", "MaxCapacity", "MaxColorPrintQuality", "MaxHeight", "MaxMonoPrintQuality", "MaxNetworkDestinations", "MaxOpticalXResolution", "MaxOpticalYResolution", "MaxScanRegions",
        "MaxWidth", "MeasuredQuantityState", "MediaHandlingDeviceFunctionType", "MediaOutActionType", "MediaSizeName",
        "MediaSize_4x6in_10x15cm_Impressions", "MediaType", "MemoryDevicesInserted", "Min", "MinHeight", "MinWidth", "MinorRevision",
        "MispickEvents", "MobileAppsService", "ModificationNumber", "MonochromeImpressions", "NetworkImpressions", "NonHPFlagCounter",
        "Normal", "NormalImpressions", "NumOfInputTrays", "NumOfNonUserReplaceableConsumables", "NumOfOutputBins",
        "NumOfUserReplaceableConsumables", "OobePhase", "OptedIn", "OutputBin", "PECounter", "PVPCartridgeCounter", "PageOrientation",
        "PagesPerJob", "PasswordStatus", "PclLineTermination", "PenInsertionTriggerSnapshotCounter", "PenStallNumber", "PenStallValue",
        "PenStallValueLocation", "PhotoCardInserts", "PhotoImpressions", "Plex", "Port", "Port9100PrintingSupport", "Power", "PowerSave",
        "PowerSaveTimeout", "PreferredLanguage", "PrefixLength", "PrintQuality", "Privacy", "ProductDerivativeFlavorStatus",
        "ProductNumber", "ProductStatusAlertID", "PromptAutoSendData", "ProxyMode", "ProxySupport", "Reason", "Red", "RegionIdentifier",
        "RegionSetupCode", "RegistrationState", "RemoteDeviceType", "Resolution", "ResolutionSetting", "ResourceType", "ResourceURI",
        "RiskyBottomMargin", "RiskyLeftMargin", "RiskyRightMargin", "RiskyTopMargin", "Rotation", "SNMP", "ScanImages", "ScanMediaSize",
        "ScanToCardCount", "ScanToHostImages", "SelectedAction", "SequenceNumber", "Severity", "Shape", "Shortcut", "Sides",
        "SignalStrength", "SingleCartridgeMode", "SipService", "SpeedDuplexNegotiationMode", "State", "Status", "StatusCategory", "Step",
        "StringId", "SubnetMask", "SubscriptionImpressions", "SuccessfulAttemptsRemaining", "SupportMessageType", "SupportedEdge",
        "SupportsMultiItemScanFromPlaten", "TijGenAndVersion", "TimeFormat", "TimeStamp", "TotalImagesSent", "TotalImpressions",
        "TotalMemory", "TotalQuickFormsButtonPresses", "TotalReceivedImages", "TransferRetryCount", "TrayLock", "TrayState", "TrayType",
        "Unit", "Units", "UpdateLockOption", "UpdateLockState", "UpdateState", "ValueFloat", "Version", "WOOBEState", "WPADStatus", "WSDiscovery", "WSPrint",
        "WebScan", "Width", "WirelessConfigUserSelectedOption", "WirelessNetworkImpressions", "WpsSupport", "WritingSystems", "XMPPConnectionState",
        "XOffset", "XResolution", "YOffset", "YResolution", "dBm",
    };

    /// <summary>Sentences chosen by the maker of the printer.</summary>
    public static readonly IReadOnlySet<string> Sentences = new HashSet<string>
    {
        "Description", "MakeAndModel", "MakeAndModelBase", "MakeAndModelFamily", "PhotoCardType", "Revision",
    };

    public static readonly IReadOnlySet<string> XmlAttributes = new HashSet<string>
    {
        "PEID", "access", "deselected", "elementXPath", "id", "lang", "length", "max", "maxLength", "min", "minLength", "schemaLocation",
        "selected", "step", "type", "typeof", "unit", "version",
    };
}
