namespace PrinterApp.Phone;

/// <summary>What the page of the phone shows.</summary>
/// <param name="ScanPages">How many scanned pages can be taken away.</param>
public sealed record PhoneWelcome(string Product, string Computer, int ScanPages);

public enum PhoneReceipt { Kept, Unsupported, Damaged, Full }

/// <param name="Content">Closed once it is sent. Its length is known.</param>
/// <param name="Name">Under which the phone keeps it. Null for a part of the page itself.</param>
public sealed record PhoneFile(Stream Content, string MediaType, string? Name = null);

/// <summary>The two things that a phone can do, and nothing else: send a file, take a scan away.</summary>
public interface IPhoneDesk
{
    PhoneWelcome Welcome { get; }

    /// <summary>A part of the page itself.</summary>
    /// <param name="path">"index.html" for the page.</param>
    PhoneFile? FindPart(string path);

    /// <param name="name">As the phone gives it: anything can be in it.</param>
    /// <param name="content">Ends after the announced length, or fails.</param>
    Task<PhoneReceipt> ReceiveAsync(string name, Stream content, CancellationToken cancellationToken);

    /// <summary>All the scanned pages in one PDF. Null when there are none any more.</summary>
    Task<PhoneFile?> TakeScanAsync(CancellationToken cancellationToken);

    /// <summary>One scanned page as a picture.</summary>
    /// <param name="page">From one.</param>
    Task<PhoneFile?> TakePictureAsync(int page, CancellationToken cancellationToken);
}
