namespace PrinterApp.Recorder.Reading;

/// <summary>A request that could change something was stopped before it left.</summary>
internal sealed class RefusedRequestException(string message) : Exception(message);
