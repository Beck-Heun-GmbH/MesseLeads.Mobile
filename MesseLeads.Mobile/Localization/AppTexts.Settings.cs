namespace MesseLeads.Mobile.Localization;

public static partial class AppTexts
{
    /// <summary>Einstellungen.</summary>
    private static readonly Dictionary<string, (string De, string En)> Settings = new(StringComparer.Ordinal)
    {
        ["Settings_Title"] = ("Einstellungen", "Settings"),
        ["Settings_Server"] = ("Server", "Server"),
        ["Settings_ActiveTradeFair"] = ("Aktive Messe", "Active trade fair"),
        ["Settings_Version"] = ("Version", "Version"),
        ["Settings_MasterData"] = ("Stammdaten", "Master data"),
        ["Settings_MasterDataDownload"] = ("Stammdaten herunterladen", "Download master data"),
        ["Settings_MasterDataNone"] = (
            "Noch keine Stammdaten auf diesem Gerät.",
            "No master data on this device yet."),
        ["Settings_MasterDataNotLoaded"] = ("Noch nicht geladen", "Not loaded yet"),
        ["Settings_MasterDataStoredFormat"] = (
            "{0} Stammdaten lokal gespeichert",
            "{0} master data entries stored on this device"),
        ["Settings_MasterDataLoading"] = ("Stammdaten werden geladen...", "Loading master data..."),
        ["Settings_MasterDataDownloadedFormat"] = (
            "{0} Stammdaten heruntergeladen",
            "{0} master data entries downloaded"),
        ["Settings_MasterDataFailedFormat"] = (
            "Fehler beim Laden: {0}",
            "Loading failed: {0}"),
        ["Settings_Privacy"] = ("Datenschutz", "Data protection"),
        ["Settings_PrivacyHint"] = (
            "Öffnet Informationen zur Datenverarbeitung und zu deinen Datenschutzrechten im Browser.",
            "Opens information about data processing and your data protection rights in the browser."),
        ["Settings_PrivacyContact"] = (
            "Datenschutz- und Löschanfragen: info@beck-heun.de",
            "Data protection and deletion requests: info@beck-heun.de"),
        ["Settings_OwnData"] = ("Eigene Daten", "Your data"),
        ["Settings_OwnDataText"] = (
            "Löscht deine Leads, Verläufe und Fotos von diesem Gerät. Daten anderer Benutzer bleiben " +
            "unberührt, und bereits hochgeladene Leads bleiben auf dem Server. Zum Wechseln des " +
            "Benutzers genügt Abmelden – dabei wird nichts gelöscht.",
            "Deletes your leads, history and photos from this device. Other users' data is left " +
            "untouched, and leads that have been uploaded stay on the server. To switch user just " +
            "sign out – nothing is deleted in the process."),
        ["Settings_OwnDataDelete"] = ("Eigene Daten löschen", "Delete your data"),
        ["Settings_OwnDataDeleteHint"] = (
            "Löscht alle eigenen Leads, Verläufe und Fotos von diesem Gerät.",
            "Deletes all of your leads, history and photos from this device."),
        ["Settings_OwnDataDeleteQuestionPendingFormat"] = (
            "Alle deine Leads, Verläufe und Fotos werden von diesem Gerät gelöscht. " +
            "{0} davon sind noch nicht hochgeladen und gehen unwiderruflich verloren. " +
            "Daten anderer Benutzer auf diesem Gerät bleiben unberührt.",
            "All of your leads, history and photos will be deleted from this device. " +
            "{0} of them have not been uploaded yet and will be lost for good. " +
            "Other users' data on this device is left untouched."),
        ["Settings_OwnDataDeleteQuestion"] = (
            "Alle deine Leads, Verläufe und Fotos werden von diesem Gerät gelöscht. " +
            "Bereits hochgeladene Leads bleiben auf dem Server erhalten. " +
            "Daten anderer Benutzer auf diesem Gerät bleiben unberührt.",
            "All of your leads, history and photos will be deleted from this device. " +
            "Leads that have been uploaded stay on the server. " +
            "Other users' data on this device is left untouched."),
        ["Settings_OwnDataDeletedNone"] = (
            "Es waren keine eigenen Daten auf diesem Gerät.",
            "There was no data of yours on this device."),
        ["Settings_OwnDataDeletedOne"] = (
            "1 Lead von diesem Gerät gelöscht.",
            "1 lead deleted from this device."),
        ["Settings_OwnDataDeletedFormat"] = (
            "{0} Leads von diesem Gerät gelöscht.",
            "{0} leads deleted from this device."),
        ["Settings_OwnDataDeleteFailedFormat"] = (
            "Löschen fehlgeschlagen: {0}",
            "Deletion failed: {0}"),
        ["Settings_OfflineLoginUntilFormat"] = (
            "Ohne Internetverbindung ist die Anmeldung auf diesem Gerät noch bis zum {0} möglich.",
            "Without an internet connection you can still sign in on this device until {0}."),
        ["Settings_OfflineLoginNone"] = (
            "Ohne Internetverbindung ist auf diesem Gerät noch keine Anmeldung möglich.",
            "Signing in without an internet connection is not possible on this device yet."),
        ["Settings_Logout"] = ("Abmelden", "Sign out"),
        ["Settings_LogoutKeepQuestion"] = (
            "Soll die Anmeldung ohne Passwort auf diesem Gerät erhalten bleiben? " +
            "Behalte sie auf deinem eigenen Gerät. Gib das Gerät an jemand anderen weiter, " +
            "entferne sie – sonst kommt der nächste Fingerabdruck in dein Konto.",
            "Should password-free sign-in stay on this device? " +
            "Keep it on your own device. If you hand the device to someone else, remove it – " +
            "otherwise the next fingerprint opens your account."),
        ["Settings_LogoutKeep"] = ("Beibehalten", "Keep"),
        ["Settings_LogoutRemove"] = ("Entfernen", "Remove"),
        ["Settings_LogoutOfflineWarning"] = (
            "Dieses Gerät hat gerade keine Internetverbindung. Die Anmeldung braucht den Server – " +
            "nach dem Abmelden kommst du erst wieder in die App, wenn eine Verbindung besteht. " +
            "Noch nicht übertragene Leads bleiben gespeichert.",
            "This device has no internet connection right now. Signing in needs the server – " +
            "after signing out you can only get back into the app once there is a connection. " +
            "Leads that have not been uploaded yet are kept."),
        ["Settings_LogoutServerUnavailable"] = (
            "Du bist auf diesem Gerät abgemeldet. Der Server konnte die Sitzung nicht bestätigen. Sie läuft spätestens 24 Stunden nach der Anmeldung ab.",
            "You are signed out on this device. The server could not confirm sign-out. The session expires within 24 hours of sign-in."),
        ["Settings_RoleAdmin"] = ("Admin", "Admin"),
        ["Settings_RoleUser"] = ("Benutzer", "User"),
        ["Settings_On"] = ("Ein", "On"),
        ["Settings_Off"] = ("Aus", "Off"),
        ["Settings_SectionSignIn"] = ("Anmeldung", "Sign-in"),
        ["Settings_SectionPrivacy"] = ("Datenschutz & Daten", "Privacy & data"),
        ["Settings_TradeFairHint"] = ("Neue Leads werden dieser Messe zugeordnet.", "New leads are assigned to this trade fair."),
        ["Settings_MasterDataShowGroups"] = ("Bereiche anzeigen", "Show sections"),
        ["Settings_MasterDataHideGroups"] = ("Bereiche ausblenden", "Hide sections"),
        ["Settings_FooterFormat"] = ("FoxyLeads {0} ({1}) · {2}", "FoxyLeads {0} ({1}) · {2}")
    };
}
