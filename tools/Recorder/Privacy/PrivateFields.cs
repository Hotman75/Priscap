namespace PrinterApp.Recorder.Privacy;

/// <summary>Where printers keep private values.</summary>
internal static class PrivateFields
{
    /// <summary>XML elements and attributes, whatever their prefix and their case.</summary>
    public static readonly IReadOnlyDictionary<string, PrivateKind> Xml = new Dictionary<string, PrivateKind>(StringComparer.OrdinalIgnoreCase)
    {
        ["SerialNumber"] = PrivateKind.Serial,
        ["UUID"] = PrivateKind.Uuid,
        ["MacAddress"] = PrivateKind.Mac,
        ["BSSID"] = PrivateKind.Mac,
        ["SSID"] = PrivateKind.NetworkName,
        ["ConsumableID"] = PrivateKind.Identifier,
        ["ConsumableUniqueID"] = PrivateKind.Identifier,
        ["FirmwareDownloadID"] = PrivateKind.Identifier,
        ["PrinterID"] = PrivateKind.Identifier,
        ["ServiceID"] = PrivateKind.Identifier,
        ["ProductDerivativeNumber"] = PrivateKind.Identifier,
        ["DeviceLocation"] = PrivateKind.Text,
        ["Location"] = PrivateKind.Text,
        ["Latitude"] = PrivateKind.Text,
        ["Longitude"] = PrivateKind.Text,
        ["DeviceContact"] = PrivateKind.Text,
        ["Contact"] = PrivateKind.Text,
        ["ContactName"] = PrivateKind.Text,
        ["CompanyName"] = PrivateKind.Text,
        ["AssetNumber"] = PrivateKind.Text,
        ["PhoneNumber"] = PrivateKind.Text,
        ["FaxNumber"] = PrivateKind.Text,
        ["EmailAddress"] = PrivateKind.Text,
        ["Email"] = PrivateKind.Text,
        ["User"] = PrivateKind.Text,
        ["UserName"] = PrivateKind.Text,
        ["Owner"] = PrivateKind.Text,
        ["Login"] = PrivateKind.Text,
        ["JobName"] = PrivateKind.Text,
        ["Password"] = PrivateKind.Text,
        ["PassPhrase"] = PrivateKind.Text,
        ["GetCommunityName"] = PrivateKind.Text,
        ["SetCommunityName"] = PrivateKind.Text,
    };

    /// <summary>IPP attributes.</summary>
    public static readonly IReadOnlyDictionary<string, PrivateKind> Ipp = new Dictionary<string, PrivateKind>
    {
        ["printer-wifi-ssid"] = PrivateKind.NetworkName,
        ["printer-wifi-password"] = PrivateKind.Text,
        ["printer-serial-number"] = PrivateKind.Serial,
        ["printer-location"] = PrivateKind.Text,
        ["printer-geo-location"] = PrivateKind.Text,
        ["printer-organization"] = PrivateKind.Text,
        ["printer-organizational-unit"] = PrivateKind.Text,
        ["printer-contact-col"] = PrivateKind.Text,
        ["printer-service-contact-col"] = PrivateKind.Text,
        ["printer-asset-tag"] = PrivateKind.Text,
        ["printer-message-from-operator"] = PrivateKind.Text,
        ["printer-current-operator"] = PrivateKind.Text,
        ["printer-state-message"] = PrivateKind.Text,
        ["printer-detailed-status-messages"] = PrivateKind.Text,
        ["requesting-user-name"] = PrivateKind.Text,
        ["requesting-user-name-allowed"] = PrivateKind.Text,
        ["requesting-user-name-denied"] = PrivateKind.Text,
        ["job-name"] = PrivateKind.Text,
        ["job-originating-user-name"] = PrivateKind.Text,
    };

    /// <summary>Names made from the model, unless somebody has changed them.</summary>
    public static readonly IReadOnlySet<string> Names = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "printer-name", "printer-info", "printer-dns-sd-name",
        "ApplicationServiceName", "DomainName", "DomainNameSuffix", "DNSSuffix", "HostName", "Name", "FriendlyName", "DeviceName", "PrinterName",
    };

    public static readonly IReadOnlySet<string> Models = new HashSet<string>
    {
        "printer-make-and-model", "MakeAndModel", "MakeAndModelBase", "MakeAndModelFamily",
    };
}
