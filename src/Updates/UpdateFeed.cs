namespace PrinterApp.Updates;

/// <param name="Latest">Where the latest release is described.</param>
/// <param name="PublicKey">See <see cref="PackageSignature"/>.</param>
/// <param name="ProductFileName">Names the packages, and is all that the server is told.</param>
public sealed record UpdateFeed(Uri Latest, string PublicKey, string ProductFileName);
