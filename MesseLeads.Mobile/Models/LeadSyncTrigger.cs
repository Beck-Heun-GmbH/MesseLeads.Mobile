using MesseLeads.Mobile.Localization;

namespace MesseLeads.Mobile.Models;

/// <summary>
/// Ausloeser eines Synchronisationslaufs.
/// </summary>
/// <remarks>
/// Gespeichert wird weiterhin der deutsche Text, damit die Eintraege im
/// Verlauf auf den Geraeten lesbar bleiben, die es schon gibt. Angezeigt wird
/// er uebersetzt; ein unbekannter Wert geht unveraendert durch.
/// </remarks>
public static class LeadSyncTrigger
{
    public const string Manual = "Manuell";
    public const string AppStart = "Automatisch (App-Start)";
    public const string Network = "Automatisch (Netz)";
    public const string SingleLead = "Einzelner Lead";
    public const string AfterLeadSave = "Nach Lead-Speicherung";

    public static string Describe(string? stored) => stored switch
    {
        Manual => Text("Sync_TriggerManual"),
        AppStart => Text("Sync_TriggerAppStart"),
        Network => Text("Sync_TriggerNetwork"),
        SingleLead => Text("Sync_TriggerSingleLead"),
        AfterLeadSave => Text("Sync_TriggerAfterLeadSave"),
        _ => stored ?? ""
    };

    private static string Text(string key) => LocalizationService.Current.Get(key);
}
