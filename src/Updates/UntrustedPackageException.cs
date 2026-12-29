namespace PrinterApp.Updates;

/// <summary>The file received is not the one that was published. It was deleted.</summary>
public sealed class UntrustedPackageException(string message) : Exception(message);
