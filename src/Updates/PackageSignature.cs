using System.Security.Cryptography;
using System.Text;

namespace PrinterApp.Updates;

/// <summary>
/// Tells whether a package comes from the publisher. A checksum published next to the package would only
/// prove that both come from the same place. The name is signed too: an older package cannot pass for a newer one.
/// </summary>
public static class PackageSignature
{
    /// <param name="publicKey">ECDSA P-256, as a base64 SubjectPublicKeyInfo.</param>
    /// <param name="signature">In base64.</param>
    public static bool IsValid(string publicKey, string packageName, Stream package, string signature)
    {
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
            return key.VerifyData(SignedText(packageName, SHA256.HashData(package)), Convert.FromBase64String(signature.Trim()), HashAlgorithmName.SHA256);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>The script that signs a package writes the same text.</summary>
    public static byte[] SignedText(string packageName, byte[] sha256) =>
        Encoding.UTF8.GetBytes($"{packageName}\n{Convert.ToHexStringLower(sha256)}\n");
}
