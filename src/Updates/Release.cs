namespace PrinterApp.Updates;

/// <summary>A published version, with what is needed to install it.</summary>
/// <param name="Size">Of the package, in bytes.</param>
/// <param name="SignatureUrl">What proves that the package comes from the publisher.</param>
public sealed record Release(string Version, string PackageName, Uri PackageUrl, long Size, Uri SignatureUrl, ReleaseNotes Notes);
