namespace PrinterApp.Ipp;

/// <summary>Status codes the app or its tools handle by name (RFC 8011, appendix B).</summary>
public enum IppStatus : ushort
{
    Ok = 0x0000,
    OkIgnoredOrSubstitutedAttributes = 0x0001,
    OkConflictingAttributes = 0x0002,

    BadRequest = 0x0400,
    Forbidden = 0x0401,
    NotAuthenticated = 0x0402,
    NotAuthorized = 0x0403,
    NotPossible = 0x0404,
    Timeout = 0x0405,
    NotFound = 0x0406,
    Gone = 0x0407,
    DocumentFormatNotSupported = 0x040A,
    AttributesOrValuesNotSupported = 0x040B,
    CharsetNotSupported = 0x040D,
    ConflictingAttributes = 0x040E,
    CompressionNotSupported = 0x040F,
    CompressionError = 0x0410,

    InternalError = 0x0500,
    OperationNotSupported = 0x0501,
    ServiceUnavailable = 0x0502,
    VersionNotSupported = 0x0503,
    DeviceError = 0x0504,
    TemporaryError = 0x0505,
    NotAcceptingJobs = 0x0506,
    Busy = 0x0507,
    MultipleDocumentJobsNotSupported = 0x0509,
}
