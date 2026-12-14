namespace MesseLeads.Mobile.Localization;

public static partial class AppTexts
{
    /// <summary>Texte, die auf mehreren Seiten vorkommen.</summary>
    private static readonly Dictionary<string, (string De, string En)> Common = new(StringComparer.Ordinal)
    {
        ["App_Name"] = ("FoxyLeads", "FoxyLeads"),

        // Updatepruefung: {0} = freigegebene Version, {1} = installierte Version.
        ["Update_AvailableTitle"] = ("Neue Version verfügbar", "New version available"),
        ["Update_AvailableTextFormat"] = (
            "Version {0} ist freigegeben, installiert ist {1}. Das Update kommt automatisch über die Geräteverwaltung, meist innerhalb eines Tages.",
            "Version {0} has been released; {1} is installed. The update is installed automatically by device management, usually within a day."),
        ["Update_RequiredTitle"] = ("Update erforderlich", "Update required"),
        ["Update_RequiredTextFormat"] = (
            "Version {1} wird nicht mehr unterstützt. Deine Leads bleiben auf dem Gerät und gehen erst raus, wenn Version {0} installiert ist. Bitte das Update über das Unternehmensportal anstoßen oder die IT ansprechen.",
            "Version {1} is no longer supported. Your leads stay on this device and will be uploaded once version {0} is installed. Please start the update from Company Portal or contact IT."),
        ["Update_UploadBlocked"] = (
            "Upload pausiert: Diese App-Version wird nicht mehr unterstützt. Deine Leads bleiben auf dem Gerät, bis das Update installiert ist.",
            "Upload paused: this app version is no longer supported. Your leads stay on this device until the update is installed."),
        ["Update_OpenPortal"] = ("Unternehmensportal öffnen", "Open Company Portal"),
        ["Update_StatusUpToDate"] = ("App ist aktuell", "App is up to date"),
        ["Update_StatusAvailableFormat"] = ("Version {0} verfügbar", "Version {0} available"),
        ["Update_StatusRequiredFormat"] = ("Update auf {0} erforderlich", "Update to {0} required"),
        ["Update_VersionBuildFormat"] = ("{0} (Build {1})", "{0} (build {1})"),
        ["Update_BuildOnlyFormat"] = ("Build {0}", "build {0}"),
        ["Common_Cancel"] = ("Abbrechen", "Cancel"),
        // Nur fuer Bildschirmleser: Beschreibungen von Symbolen und Kacheln.
        ["A11y_Back"] = ("Zurück", "Back"),
        ["A11y_Home"] = ("Zur Startseite", "Go to home"),
        ["A11y_Menu"] = ("Menü", "Menu"),
        ["A11y_OpenSync"] = ("Öffnet die Übertragung.", "Opens the upload screen."),
        ["A11y_DraftsFormat"] = ("{0} Entwürfe öffnen", "Open {0} drafts"),
        ["A11y_SelectedFormat"] = ("{0}, ausgewählt", "{0}, selected"),
        ["A11y_NotSelectedFormat"] = ("{0}, nicht ausgewählt", "{0}, not selected"),
        ["Common_Delete"] = ("Löschen", "Delete"),
        ["Common_Open"] = ("Öffnen", "Open"),
        ["Common_Refresh"] = ("Aktualisieren", "Refresh"),
        ["Common_Back"] = ("Zurück", "Back"),
        ["Common_Next"] = ("Weiter", "Next"),
        ["Common_Edit"] = ("Bearbeiten", "Edit"),
        ["Common_Retry"] = ("Erneut versuchen", "Try again"),
        ["Common_Error"] = ("Fehler", "Error"),
        ["Common_UnknownError"] = ("Unbekannter Fehler.", "Unknown error."),
        ["Common_ErrorFormat"] = ("Fehler: {0}", "Error: {0}"),
        ["Common_Success"] = ("Erfolgreich", "Successful"),
        ["Common_Loading"] = ("Wird geladen...", "Loading..."),
        ["Common_SelectImage"] = ("Bild auswählen", "Choose an image"),
        ["Common_User"] = ("Benutzer", "User"),
        ["Common_ServerResponseUnreadable"] = (
            "Die Serverantwort konnte nicht gelesen werden.",
            "The server response could not be read."),
        ["Common_ServerResponseInvalid"] = (
            "Die Serverantwort hatte ein ungültiges Format.",
            "The server response had an invalid format."),
        ["Common_SessionExpired"] = (
            "Die Anmeldung ist abgelaufen. Bitte melde dich erneut an.",
            "Your session has expired. Please sign in again."),

        ["Language_Switch"] = ("Sprache", "Language"),
        ["Language_German"] = ("Deutsch", "German"),
        ["Language_English"] = ("Englisch", "English"),
        ["Language_Hint"] = (
            "Schaltet die App zwischen Deutsch und Englisch um.",
            "Switches the app between German and English."),

        ["Menu_Drafts"] = ("Entwürfe öffnen", "Open drafts"),
        ["Menu_History"] = ("Verlauf öffnen", "Open history"),
        ["Menu_Sync"] = ("Synchronisieren", "Synchronise"),
        ["Menu_Settings"] = ("Einstellungen", "Settings"),
        ["Menu_Home"] = ("Startseite", "Home"),

        ["Privacy_Title"] = ("Datenschutzerklärung", "Privacy notice"),
        ["Privacy_Open"] = ("Datenschutzerklärung öffnen", "Open privacy notice"),
        ["Privacy_OpenHint"] = (
            "Öffnet die Datenschutzerklärung von FoxyLeads im Browser.",
            "Opens the FoxyLeads privacy notice in the browser."),
        ["Privacy_OpenFailedFormat"] = (
            "Die Datenschutzerklärung konnte nicht geöffnet werden. Bitte prüfe deine Internetverbindung. " +
            "Du erreichst sie unter {0}. Für Datenschutz- und Löschanfragen: info@beck-heun.de.",
            "The privacy notice could not be opened. Please check your internet connection. " +
            "You can reach it at {0}. For data protection and deletion requests: info@beck-heun.de."),

        ["Contact_Salutation"] = ("Anrede", "Salutation"),
        ["Contact_FirstName"] = ("Vorname", "First name"),
        ["Contact_LastName"] = ("Nachname", "Last name"),
        ["Contact_Company"] = ("Firma", "Company"),
        ["Contact_JobTitle"] = ("Position", "Job title"),
        ["Contact_Email"] = ("E-Mail", "Email"),
        ["Contact_Phone"] = ("Telefon", "Phone"),
        ["Contact_Mobile"] = ("Mobil", "Mobile phone"),
        ["Contact_Website"] = ("Webseite", "Website"),
        ["Contact_Address"] = ("Adresse", "Address"),
        ["Contact_Street"] = ("Straße und Hausnummer", "Street and number"),
        ["Contact_PostalCode"] = ("PLZ", "Postal code"),
        ["Contact_City"] = ("Ort", "City"),
        ["Contact_Country"] = ("Land", "Country")
    };
}
