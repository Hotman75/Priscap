namespace PrinterApp.Bridge.Contract;

/// <summary>Message keys. The interface turns them into sentences.</summary>
public static class BridgeErrorCodes
{
    public const string Unexpected = "error.unexpected";
    public const string UnknownCommand = "error.unknownCommand";
    public const string InvalidRequest = "error.invalidRequest";
    public const string Canceled = "error.canceled";
    public const string StorageFailed = "error.storageFailed";

    public static IReadOnlyList<string> All { get; } =
        [Unexpected, UnknownCommand, InvalidRequest, Canceled, StorageFailed];
}
