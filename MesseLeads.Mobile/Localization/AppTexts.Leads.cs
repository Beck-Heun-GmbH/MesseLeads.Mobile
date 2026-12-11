namespace MesseLeads.Mobile.Localization;

public static partial class AppTexts
{
    /// <summary>Entwuerfe, Verlauf und die Beschreibung eines Leads.</summary>
    private static readonly Dictionary<string, (string De, string En)> Leads = new(StringComparer.Ordinal)
    {
        ["Lead_Unnamed"] = ("Unbenannter Lead", "Unnamed lead"),
        ["Lead_Complete"] = ("Vollständig", "Complete"),
        ["Lead_MissingFormat"] = ("Fehlt: {0}", "Missing: {0}"),
        ["Lead_MissingCompanyOrName"] = ("Firma oder Name", "Company or name"),
        ["Lead_MissingEmailOrPhone"] = ("E-Mail oder Telefon", "Email or phone"),
        ["Lead_MissingSelection"] = ("Auswahl", "Selection"),
        ["Lead_NoContactData"] = ("Noch keine Kontaktdaten", "No contact details yet"),
        ["Lead_NoContactDataShort"] = ("Keine Kontaktdaten", "No contact details"),
        ["Lead_CountOne"] = ("1 Lead", "1 lead"),
        ["Lead_CountFormat"] = ("{0} Leads", "{0} leads"),
        ["Lead_PhotoCountOne"] = ("1 Foto", "1 photo"),
        ["Lead_PhotoCountFormat"] = ("{0} Fotos", "{0} photos"),
        ["Lead_CountJoin"] = (" und ", " and "),

        ["Drafts_Title"] = ("Entwürfe", "Drafts"),
        ["Drafts_Intro"] = (
            "Noch nicht übertragene Leads auf diesem Gerät. Fertige Leads findest du im Verlauf.",
            "Leads on this device that have not been uploaded yet. Finished leads are in the history."),
        ["Drafts_SearchPlaceholder"] = (
            "Firma, Name, E-Mail, Ort ...",
            "Company, name, email, city ..."),
        ["Drafts_Empty"] = ("Noch keine Entwürfe vorhanden.", "No drafts yet."),
        ["Drafts_NoMatchFormat"] = ("Kein Entwurf passt zu „{0}“.", "No draft matches “{0}”."),
        ["Drafts_UploadFailed"] = ("Upload fehlgeschlagen", "Upload failed"),
        ["Drafts_GroupFailed"] = ("Fehlgeschlagen", "Failed"),
        ["Drafts_GroupUnfinished"] = ("Noch nicht abgeschlossen", "Not finished yet"),
        ["Drafts_GroupPending"] = ("Wartet auf Upload", "Waiting for upload"),
        ["Drafts_CountOne"] = ("1 Entwurf", "1 draft"),
        ["Drafts_CountFormat"] = ("{0} Entwürfe", "{0} drafts"),
        ["Drafts_FailedCountFormat"] = ("{0} fehlgeschlagen", "{0} failed"),
        ["Drafts_IncompleteCountFormat"] = ("{0} unvollständig", "{0} incomplete"),
        ["Drafts_UploadingFormat"] = ("„{0}“ wird übertragen...", "“{0}” is being uploaded..."),
        ["Drafts_DeleteTitle"] = ("Entwurf löschen", "Delete draft"),
        ["Drafts_DeleteQuestionFormat"] = (
            "\"{0}\" wird mit allen Fotos von diesem Gerät gelöscht. " +
            "Der Lead wurde noch nicht übertragen und ist danach unwiderruflich weg.",
            "\"{0}\" will be deleted from this device together with all photos. " +
            "The lead has not been uploaded yet and cannot be recovered afterwards."),
        ["Drafts_RetryCountFormat"] = ("{0} Versuche", "{0} attempts"),
        ["Drafts_NextRetryFormat"] = ("nächster Versuch ab {0}", "next attempt from {0}"),
        ["Drafts_StatusDraft"] = ("Entwurf - noch nicht abgeschlossen", "Draft – not finished yet"),
        ["Drafts_StatusPendingUpload"] = ("Wartet auf Upload", "Waiting for upload"),
        ["Drafts_StatusPendingUpdate"] = ("Änderung wartet", "Change pending"),
        ["Drafts_ChangedFormat"] = ("Geändert: {0}", "Changed: {0}"),

        ["History_Title"] = ("Verlauf", "History"),
        ["History_Intro"] = (
            "Bereits erfasste Leads. Änderungen werden beim Speichern an den Server übertragen.",
            "Leads you have already captured. Changes are sent to the server when you save."),
        ["History_Empty"] = ("Noch keine fertigen Leads vorhanden.", "No finished leads yet."),
        ["History_StatusPendingUpdate"] = ("Änderung wartet auf Upload", "Change waiting for upload"),
        ["History_StatusSynced"] = ("Synchronisiert", "Synchronised"),
        ["History_CapturedFormat"] = ("Erfasst: {0}", "Captured: {0}"),
        ["History_UploadedFormat"] = ("Übertragen: {0}", "Uploaded: {0}"),
        ["History_FilterFormat"] = (
            "Leads der Synchronisation vom {0}",
            "Leads from the synchronisation on {0}"),
        ["History_FilterClear"] = ("Alle anzeigen", "Show all"),
        ["History_FilterEmpty"] = (
            "Von diesem Lauf liegt kein Lead mehr auf dem Gerät.",
            "None of this run's leads are on this device any more.")
    };
}
