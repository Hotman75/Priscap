namespace PrinterApp.Ipp.Client;

/// <summary>What is needed to recognize a self-signed certificate.</summary>
/// <param name="Host">The device that presented it.</param>
/// <param name="Fingerprint">SHA-256, in lowercase hexadecimal.</param>
public sealed record DeviceCertificate(string Host, string Fingerprint, DateTimeOffset ExpiresAt);
