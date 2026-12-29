namespace PrinterApp.App.Ink;

/// <summary>What this application printed between two readings of the counters: one print, or several that no reading separates.</summary>
/// <param name="Begun">When the first one began.</param>
/// <param name="Ended">When the last one was over. Null while it goes on, or when the application was closed before.</param>
/// <param name="Pages">Printed sides that came out, as far as the printer says, copies included.</param>
/// <param name="After">When this application had printed before the first one, whether or not a page came out.</param>
internal sealed record OwnPrints(DateTimeOffset Begun, DateTimeOffset? Ended, long Pages, DateTimeOffset? After = null);
