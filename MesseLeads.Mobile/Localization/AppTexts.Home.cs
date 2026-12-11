namespace MesseLeads.Mobile.Localization;

public static partial class AppTexts
{
    /// <summary>Startseite, Messeauswahl und Lead-Start.</summary>
    private static readonly Dictionary<string, (string De, string En)> Home = new(StringComparer.Ordinal)
    {
        ["Home_GreetingFormat"] = ("Hallo {0} 👋", "Hello {0} 👋"),
        ["Home_StartProblemTitle"] = ("Startproblem", "Start-up problem"),
        ["Home_StartProblemText"] = (
            "Die Startseite konnte nicht geladen werden. Bitte melde dich erneut an.",
            "The home screen could not be loaded. Please sign in again."),
        ["Home_ForeignLeads"] = ("Fremde Leads auf diesem Gerät", "Other users' leads on this device"),
        ["Home_ForeignLeadsOne"] = (
            "1 Lead eines anderen Benutzers wartet noch auf den Upload. " +
            "Er geht erst raus, wenn sich dieser Benutzer hier wieder anmeldet.",
            "1 lead belonging to another user is still waiting to be uploaded. " +
            "It will only be sent once that user signs in here again."),
        ["Home_ForeignLeadsManyFormat"] = (
            "{0} Leads eines anderen Benutzers warten noch auf den Upload. " +
            "Sie gehen erst raus, wenn sich dieser Benutzer hier wieder anmeldet.",
            "{0} leads belonging to another user are still waiting to be uploaded. " +
            "They will only be sent once that user signs in here again."),
        ["Home_UnassignedDataTitle"] = ("Altdaten ohne Kontozuordnung", "Older data without an assigned account"),
        ["Home_UnassignedDataText"] = (
            "Auf diesem Gerät sind ältere Daten gespeichert, die keinem Konto eindeutig zugeordnet werden können. Sie bleiben lokal gesperrt.",
            "This device has older data that cannot be reliably linked to an account. It remains locked on this device."),
        ["Home_StatsTitle"] = ("Deine Leads", "Your leads"),
        ["Home_StatsToday"] = ("Heute", "Today"),
        ["Home_StatsTradeFair"] = ("Diese Messe", "This trade fair"),
        ["Home_StatsDrafts"] = ("Entwürfe", "Drafts"),
        ["Home_FailedUploadsTitleFormat"] = ("Nicht gesendet: {0}", "Not sent: {0}"),
        ["Home_FailedUploadsReasonFormat"] = ("Letzter Fehler: {0}", "Last error: {0}"),
        ["Home_FailedUploadsHint"] = (
            "Der letzte Versuch ist gescheitert. Die App versucht es später erneut.",
            "The last attempt failed. The app will try again later."),
        ["Home_SendNow"] = ("Jetzt senden", "Send now"),
        ["Home_HowToCapture"] = ("Wie möchtest du den Lead erfassen?", "How would you like to capture the lead?"),
        ["Home_HowToCaptureHint"] = (
            "Wähle den passenden Erfassungsweg für den Messekontakt.",
            "Choose how you want to capture this trade fair contact."),
        ["Home_NoLocalLeads"] = ("Noch keine lokalen Leads", "No local leads yet"),
        ["Home_LocalLeadsFormat"] = ("{0} lokale Lead(s)", "{0} local lead(s)"),
        ["Home_PendingWaitingFormat"] = ("{0} warten", "{0} waiting"),
        ["Home_NoPendingUploads"] = ("Keine offenen Uploads", "No pending uploads"),
        ["Home_UploadsPending"] = ("Uploads offen", "Uploads pending"),
        ["Home_Synced"] = ("Synchronisiert", "Synchronised"),
        ["Home_NeverSynced"] = ("Noch keine Synchronisation", "Not synchronised yet"),
        ["Home_LastSyncFormat"] = ("Letzter Sync: {0}", "Last sync: {0}"),
        ["Home_Syncing"] = ("Synchronisiere...", "Synchronising..."),
        ["Home_NoDrafts"] = ("Noch keine Entwürfe", "No drafts yet"),
        ["Home_PendingUploadsZero"] = ("0 offene Uploads", "0 pending uploads"),
        ["Home_TradeFairHeaderFormat"] = ("FoxyLeads · {0}", "FoxyLeads · {0}"),

        ["Start_Title"] = ("Lead erfassen", "Capture lead"),
        ["Start_NewLead"] = ("Neuer Lead", "New lead"),
        ["Start_HowToBegin"] = ("Wie möchtest du beginnen?", "How would you like to start?"),
        ["Start_HowToBeginHint"] = (
            "Wähle den passenden Startpunkt für den neuen Messekontakt.",
            "Choose where to start for this new trade fair contact."),
        ["Start_PhotoTitle"] = ("Visitenkarte fotografieren", "Photograph business card"),
        ["Start_PhotoHint"] = (
            "Kamera direkt öffnen und Daten erkennen.",
            "Open the camera and read the details."),
        ["Start_PhotoHintLong"] = (
            "Kamera direkt öffnen und Daten automatisch erkennen.",
            "Open the camera and read the details automatically."),
        ["Start_GalleryTitle"] = ("Bild auswählen", "Choose an image"),
        ["Start_GalleryHint"] = (
            "Foto aus der Galerie übernehmen.",
            "Use a photo from your gallery."),
        ["Start_GalleryHintLong"] = (
            "Foto aus der Galerie übernehmen und analysieren.",
            "Use a photo from your gallery and analyse it."),
        ["Start_QrTitle"] = ("QR-Code scannen", "Scan QR code"),
        ["Start_QrHint"] = (
            "QR-Code lesen und Lead direkt vorbereiten.",
            "Read the QR code and prepare the lead right away."),
        ["Start_ManualTitle"] = ("Manuell erfassen", "Enter manually"),
        ["Start_ManualHint"] = (
            "Lead ohne Foto oder QR-Code anlegen.",
            "Create a lead without a photo or QR code."),

        ["LeadSaved_SyncedTitle"] = ("Lead gespeichert und synchronisiert", "Lead saved and synchronised"),
        ["LeadSaved_SyncingTitle"] = ("Lead gespeichert", "Lead saved"),
        ["LeadSaved_PartialTitle"] = ("Lead synchronisiert, Foto wartet", "Lead synchronised, photo pending"),
        ["LeadSaved_LocalTitle"] = ("Lead lokal gespeichert", "Lead saved on this device"),
        ["LeadSaved_SyncedText"] = (
            "Die Daten sind auf dem Server angekommen.",
            "The data has reached the server."),
        ["LeadSaved_SyncingText"] = (
            "Die Synchronisation läuft im Hintergrund.",
            "Synchronisation is running in the background."),
        ["LeadSaved_PartialText"] = (
            "Die Kontaktdaten sind gespeichert. Das Foto wird beim nächsten Sync erneut übertragen.",
            "The contact details are saved. The photo will be sent again with the next sync."),
        ["LeadSaved_LocalText"] = (
            "Keine Verbindung erkannt. Die Synchronisation wird später nachgeholt.",
            "No connection detected. Synchronisation will follow later."),

        ["TradeFair_Select"] = ("Messe auswählen", "Select trade fair"),
        ["TradeFair_None"] = ("Keine Messe ausgewählt", "No trade fair selected"),
        ["TradeFair_Apply"] = ("Messe übernehmen", "Use this trade fair"),
        ["TradeFair_Save"] = ("Messe speichern", "Save trade fair"),
        ["TradeFair_Loading"] = ("Messen werden geladen...", "Loading trade fairs..."),
        ["TradeFair_LoadFailedFormat"] = (
            "Messen konnten nicht geladen werden: {0}",
            "Trade fairs could not be loaded: {0}"),
        ["TradeFair_Offline"] = (
            "Offline-Modus: lokal gespeicherte Messen werden angezeigt.",
            "Offline mode: showing the trade fairs stored on this device."),
        ["TradeFair_NoneFromServer"] = (
            "Der Server hat keine aktive Messe geliefert.",
            "The server did not return an active trade fair."),
        ["TradeFair_ChoosePrompt"] = (
            "Bitte wähle die Messe aus, auf der du Leads erfassen möchtest.",
            "Please choose the trade fair where you are capturing leads."),
        ["TradeFair_ChooseFirst"] = (
            "Bitte zuerst eine Messe auswählen.",
            "Please select a trade fair first."),
        ["TradeFair_PleaseSelect"] = (
            "Bitte eine Messe auswählen.",
            "Please select a trade fair."),
        ["TradeFair_NoneAvailable"] = (
            "Keine Messe verfügbar. Prüfe Verbindung und Server, oder lade erneut.",
            "No trade fair available. Check your connection and the server, or reload."),
        ["TradeFair_Saved"] = (
            "Aktive Messe gespeichert. Neue Leads werden dieser Messe zugeordnet.",
            "Active trade fair saved. New leads will be assigned to it."),
        ["TradeFair_NoneActive"] = ("Keine aktive Messe verfügbar.", "No active trade fair available."),
        ["TradeFair_SaveHint"] = (
            "Wähle eine Messe und speichere sie für neue Leads.",
            "Choose a trade fair and save it for new leads.")
    };
}
