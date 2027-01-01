namespace PrinterApp.PrinterSim.Scenarios;

/// <summary>What happens to a device. It only names the event: each model has its own way to report it.</summary>
public sealed record Scenario(string Name, string Description)
{
    /// <summary>New jobs are refused as "busy".</summary>
    public bool RefusesJobs { get; private init; }

    /// <summary>The port is really closed.</summary>
    public bool IsOffline { get; private init; }

    /// <summary>It only changes the page the printer makes itself.</summary>
    public bool IsAboutPage { get; private init; }

    public static Scenario Normal { get; } = new("normal", "Ready.");
    public static Scenario TrayEmpty { get; } = new("tray-empty", "Out of paper.");
    public static Scenario InkLow { get; } = new("ink-low", "Ink very low.");
    /// <summary>Not to be chosen: a printer comes to it from the one above, once told to go on.</summary>
    public static Scenario InkConfirmed { get; } = new("ink-confirmed", "Ink very low, and told to go on.");
    public static Scenario Jam { get; } = new("jam", "Paper jam.");
    public static Scenario FeederMisfeed { get; } = new("feeder-misfeed", "The scanner does not catch the sheets of its feeder.");
    /// <summary>A stop that only this maker has a word for.</summary>
    public static Scenario Unfamiliar { get; } = new("unfamiliar", "Waste ink pad near end of life.");
    public static Scenario PagePassword { get; } = new("page-password", "The page of the printer asks for a password.") { IsAboutPage = true };
    public static Scenario PageRenamed { get; } = new("page-renamed", "The page of the printer sends to a name this network does not know.") { IsAboutPage = true };
    public static Scenario PageSecure { get; } = new("page-secure", "The page of the printer is encrypted, with a certificate nobody vouches for.") { IsAboutPage = true };
    public static Scenario Busy { get; } = new("busy", "Busy with another job.") { RefusesJobs = true };
    public static Scenario Offline { get; } = new("offline", "Switched off or unplugged from the network.") { IsOffline = true };

    public static IReadOnlyList<Scenario> All { get; } = [Normal, TrayEmpty, InkLow, Jam, FeederMisfeed, Unfamiliar, PagePassword, PageRenamed, PageSecure, Busy, Offline];

    public static Scenario? Find(string name) => All.FirstOrDefault(s => s.Name == name);
}
