namespace PrinterApp.Documents;

/// <summary>Why a document cannot be opened or drawn.</summary>
public enum DocumentError
{
    UnsupportedFormat,
    Damaged,
    PasswordRequired,
    WrongPassword,

    /// <summary>More pixels, points or bytes than what is accepted, see <see cref="DocumentLimits"/>.</summary>
    TooLarge,

    /// <summary>No content at all, or a document without any page.</summary>
    Empty,

    /// <summary>The file is missing, refused or was lost while reading: the inner exception tells which.</summary>
    Unreadable,
}
