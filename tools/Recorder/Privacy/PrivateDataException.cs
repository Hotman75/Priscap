namespace PrinterApp.Recorder.Privacy;

/// <summary>Something private would have been written. The message never shows it.</summary>
internal sealed class PrivateDataException(string message) : Exception(message);
