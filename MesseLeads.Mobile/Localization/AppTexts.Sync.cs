namespace MesseLeads.Mobile.Localization;

public static partial class AppTexts
{
    /// <summary>Synchronisationsseite und Synchronisationsverlauf.</summary>
    private static readonly Dictionary<string, (string De, string En)> Sync = new(StringComparer.Ordinal)
    {
        ["Sync_Title"] = ("Synchronisation", "Synchronisation"),
        ["Sync_PendingUploads"] = ("Offene Uploads", "Pending uploads"),
        ["Sync_Start"] = ("Jetzt synchronisieren", "Synchronise now"),
        ["Sync_NotUploaded"] = ("Nicht übertragen", "Not uploaded"),
        ["Sync_TapToOpen"] = ("Zum Öffnen tippen", "Tap to open"),
        ["Sync_History"] = ("Verlauf", "History"),
        ["Sync_HistoryEmpty"] = (
            "Noch keine Synchronisationen durchgeführt.",
            "No synchronisation has run yet."),
        ["Sync_HistoryTapToOpenLead"] = ("Zum Öffnen des Leads tippen", "Tap to open the lead"),
        ["Sync_HistoryTapToOpenLeadsFormat"] = (
            "Zum Anzeigen der {0} Leads tippen",
            "Tap to show the {0} leads"),
        ["Sync_PendingFormat"] = ("{0} warten.", "{0} waiting."),
        ["Sync_NothingPending"] = ("Keine offenen Uploads.", "No pending uploads."),
        ["Sync_Preparing"] = ("Synchronisation wird vorbereitet...", "Preparing synchronisation..."),
        ["Sync_Cancelling"] = ("Wird abgebrochen...", "Cancelling..."),
        ["Sync_TriggerManual"] = ("Manuell", "Manual"),
        ["Sync_TriggerAppStart"] = ("Automatisch (App-Start)", "Automatic (app start)"),
        ["Sync_TriggerNetwork"] = ("Automatisch (Netz)", "Automatic (network)"),
        ["Sync_TriggerSingleLead"] = ("Einzelner Lead", "Single lead"),
        ["Sync_TriggerAfterLeadSave"] = ("Nach Lead-Speicherung", "After saving a lead"),

        ["Sync_NoToken"] = (
            "Die Anmeldung gilt nur auf diesem Gerät. Zum Übertragen bitte mit Internetverbindung neu anmelden.",
            "You are signed in on this device only. To upload, sign in again with an internet connection."),
        ["Sync_LeadNotFound"] = (
            "Der Lead wurde auf diesem Gerät nicht gefunden.",
            "The lead was not found on this device."),
        ["Sync_LeadProgressFormat"] = ("Lead {0} von {1} · {2}", "Lead {0} of {1} · {2}"),
        ["Sync_LeadsTransferred"] = ("Leads übertragen.", "Leads uploaded."),
        ["Sync_UploadFailed"] = ("Upload fehlgeschlagen.", "Upload failed."),
        ["Sync_PhotoProgressFormat"] = ("Foto · {0}", "Photo · {0}"),
        ["Sync_PhotoProgressCountFormat"] = ("Foto {0} von {1} · {2}", "Photo {0} of {1} · {2}"),
        ["Sync_PhotoPrefixFormat"] = ("Foto: {0}", "Photo: {0}"),
        ["Sync_PhotosPrefixFormat"] = ("Fotos: {0}", "Photos: {0}"),
        ["Sync_PhotoFileMissing"] = (
            "Foto: die lokale Datei wurde nicht gefunden.",
            "Photo: the local file was not found."),
        ["Sync_InvalidServerResponse"] = ("Ungültige Serverantwort.", "Invalid server response."),
        ["Sync_NoServerDetails"] = ("Keine Serverdetails.", "No details from the server."),
        ["Sync_DoneSoFarFormat"] = (
            "{0} Lead(s) und {1} Bild(er) übertragen. ",
            "{0} lead(s) and {1} image(s) uploaded. "),
        ["Sync_CancelledAfterFormat"] = (
            "{0} Lead(s) und {1} Bild(er) übertragen, dann abgebrochen: {2}",
            "{0} lead(s) and {1} image(s) uploaded, then cancelled: {2}"),
        ["Sync_FailedFormatLong"] = (
            "Synchronisation fehlgeschlagen: {0}",
            "Synchronisation failed: {0}"),
        ["Sync_SessionExpiredFormat"] = (
            "{0}Die Anmeldung ist abgelaufen. Bitte melde dich erneut an - " +
            "die noch offenen Leads bleiben lokal gespeichert.",
            "{0}Your session has expired. Please sign in again - " +
            "the leads still pending stay stored on this device."),
        ["Sync_OfflineAfterFormat"] = (
            "{0}Danach war der Server nicht mehr erreichbar - der Rest bleibt lokal gespeichert.",
            "{0}After that the server could not be reached - the rest stays stored on this device."),
        ["Sync_Offline"] = (
            "Keine Verbindung zum Server. Die offenen Leads bleiben lokal " +
            "gespeichert und gehen beim nächsten Versuch raus.",
            "No connection to the server. The pending leads stay stored on this device " +
            "and will go out with the next attempt."),
        ["Sync_CancelledAfterDoneFormat"] = (
            "{0}Dann abgebrochen - der Rest bleibt lokal gespeichert.",
            "{0}Then cancelled - the rest stays stored on this device."),
        ["Sync_Cancelled"] = (
            "Abgebrochen. Es bleibt alles lokal gespeichert.",
            "Cancelled. Everything stays stored on this device."),
        ["Sync_SummaryOkFormat"] = (
            "{0} Lead(s) und {1} Bild(er) synchronisiert.",
            "{0} lead(s) and {1} image(s) synchronised."),
        ["Sync_SummaryFailedFormat"] = (
            "{0} Lead(s), {1} Bild(er) synchronisiert. {2} Fehler.",
            "{0} lead(s), {1} image(s) synchronised. {2} errors."),
        ["Sync_AffectedMoreFormat"] = (
            "{0} Betroffen: {1} und {2} weitere.",
            "{0} Affected: {1} and {2} more."),
        ["Sync_AffectedFormat"] = ("{0} Betroffen: {1}.", "{0} Affected: {1}."),
        ["Sync_DurationUnderOneSecond"] = ("unter 1 s", "under 1 s"),
        ["Sync_DurationSecondsFormat"] = ("{0} s", "{0} s"),
        ["Sync_LeadsFormat"] = ("Leads: {0}/{1}", "Leads: {0}/{1}"),
        ["Sync_ImagesFormat"] = ("Bilder: {0}", "Images: {0}"),
        ["Sync_FailedFormat"] = ("Fehler: {0}", "Errors: {0}")
    };
}
