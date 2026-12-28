namespace PrinterApp.Recorder.Privacy;

/// <summary>
/// IPP attributes with a free text, a name or an address that never tell anything about an owner. An
/// answer with an unknown one is not written.
/// </summary>
internal static class PublicAttributes
{
    public static readonly IReadOnlySet<string> Names = new HashSet<string>
    {
        "charset-configured", "charset-supported", "compression-supported", "copies-supported", "detailed-status-message",
        "device-service-uuid", "document-format-default", "document-format-supported",
        "document-format-varying-attributes", "document-format-version-supported", "epcl-version-supported",
        "generated-natural-language-supported", "identify-actions-default", "identify-actions-supported", "ipp-features-supported",
        "ipp-versions-supported", "job-constraints-supported", "job-creation-attributes-supported", "job-hold-until-supported",
        "job-password-repertoire-configured", "job-resolvers-supported", "job-sheets-default", "job-sheets-supported",
        "jpeg-k-octets-supported", "jpeg-x-dimension-supported", "jpeg-y-dimension-supported", "marker-colors", "marker-message",
        "marker-names", "marker-types", "media-col-database", "media-col-default", "media-col-ready", "media-col-supported",
        "media-database", "media-default", "media-info", "media-key", "media-ready", "media-size-supported", "media-source-supported",
        "media-supported", "media-type-supported", "member-uris", "multiple-document-handling-default",
        "multiple-document-handling-supported", "multiple-operation-time-out-action", "natural-language-configured",
        "notify-schemes-supported", "output-bin-default", "output-bin-supported", "output-device-uuid-supported", "output-mode-default",
        "output-mode-supported", "pclm-compression-method-preferred", "pclm-raster-back-side", "pclm-source-resolution-default",
        "pclm-source-resolution-supported", "pdf-versions-supported", "pdl-override-supported",
        "presentation-direction-number-up-default", "presentation-direction-number-up-supported", "print-color-mode-default",
        "print-color-mode-supported", "print-content-optimize-default", "print-content-optimize-supported",
        "print-rendering-intent-default", "print-rendering-intent-supported", "print-scaling-default", "print-scaling-supported",
        "printer-alert", "printer-alert-description", "printer-camera-image-uri", "printer-charge-info-uri",
        "printer-config-change-date-time", "printer-config-changes", "printer-current-time",
        "printer-device-id", "printer-driver-installer", "printer-finisher", "printer-finisher-description", "printer-finisher-supplies",
        "printer-finisher-supplies-description", "printer-firmware-name", "printer-firmware-patches", "printer-firmware-string-version",
        "printer-firmware-version", "printer-get-attributes-supported", "printer-icc-profiles", "printer-icons", "printer-input-tray",
        "printer-kind", "printer-make-and-model", "printer-mandatory-job-attributes", "printer-more-info",
        "printer-more-info-manufacturer", "printer-output-tray", "printer-privacy-policy-uri", "printer-resolution-default",
        "printer-resolution-supported", "printer-resource-ids", "printer-settable-attributes-supported", "printer-state-change-date-time",
        "printer-state-reasons", "printer-static-resource-directory-uri", "printer-storage",
        "printer-strings-uri", "printer-supply", "printer-supply-description", "printer-supply-info-uri", "printer-uri-supported",
        "printer-uuid", "printer-wifi-state", "printer-xri-supported", "pwg-raster-document-resolution-supported",
        "pwg-raster-document-sheet-back", "pwg-raster-document-type-supported", "reference-uri-schemes-supported", "sides-default",
        "sides-supported", "status-message", "urf-supported", "uri-authentication-supported", "uri-security-supported",
        "which-jobs-supported",
    };
}
