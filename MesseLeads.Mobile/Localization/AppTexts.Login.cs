namespace MesseLeads.Mobile.Localization;

public static partial class AppTexts
{
    /// <summary>Anmeldung und Passwortwechsel.</summary>
    private static readonly Dictionary<string, (string De, string En)> Login = new(StringComparer.Ordinal)
    {
        ["Login_Subtitle"] = (
            "Bitte mit deinem Messe-App-Benutzer anmelden.",
            "Please sign in with your trade fair app account."),
        ["Login_UserName"] = ("Benutzername", "User name"),
        ["Login_Password"] = ("Passwort", "Password"),
        ["Login_Submit"] = ("Anmelden", "Sign in"),
        ["Login_SecureTransfer"] = (
            "Deine Daten werden sicher übertragen.",
            "Your data is transferred securely."),
        ["Login_DevelopedBy"] = ("Entwickelt und programmiert von", "Designed and developed by"),
        ["Login_VersionFormat"] = ("Version {0} ({1})", "Version {0} ({1})"),
        ["Login_MissingCredentials"] = (
            "Bitte Benutzername und Passwort eingeben.",
            "Please enter your user name and password."),
        ["Login_Failed"] = ("Login fehlgeschlagen.", "Sign-in failed."),
        ["Login_MissingUserId"] = (
            "Der Server hat keine gültige Benutzer-ID geliefert.",
            "The server did not return a valid user ID."),
        ["Login_FailedFormat"] = (
            "Login konnte nicht ausgeführt werden: {0}",
            "Sign-in could not be completed: {0}"),
        ["Login_FailedHttpFormat"] = (
            "Login fehlgeschlagen. HTTP {0}.",
            "Sign-in failed. HTTP {0}."),
        ["Login_ServerUnreachable"] = (
            "Der Server ist nicht erreichbar.",
            "The server cannot be reached."),

        ["Login_OfflineTitle"] = ("Ohne Verbindung angemeldet", "Signed in offline"),
        ["Login_OfflineUnlocked"] = (
            "Leads lassen sich erfassen. Die Übertragung startet, sobald wieder eine Verbindung besteht.",
            "You can capture leads. Uploading starts as soon as there is a connection again."),
        ["Login_OfflineUnlockedFormat"] = (
            "Leads lassen sich erfassen. Die Übertragung startet, sobald wieder eine Verbindung besteht. " +
            "Ohne Verbindung ist die Anmeldung noch bis zum {0} möglich.",
            "You can capture leads. Uploading starts as soon as there is a connection again. " +
            "Signing in offline stays possible until {0}."),
        ["Login_OfflineExpired"] = (
            "Die letzte Anmeldung mit Verbindung ist zu lange her. Bitte einmal mit Internetverbindung anmelden.",
            "Your last sign-in with a connection is too long ago. Please sign in once with an internet connection."),
        ["Login_OfflineUnavailable"] = (
            "Der Server ist nicht erreichbar, und auf diesem Gerät war noch niemand angemeldet. " +
            "Die erste Anmeldung braucht eine Internetverbindung.",
            "The server cannot be reached, and nobody has signed in on this device yet. " +
            "The first sign-in needs an internet connection."),
        ["Login_OfflineLockedFormat"] = (
            "Zu viele Fehlversuche ohne Verbindung. Bitte in {0} Minute(n) erneut versuchen oder mit Internetverbindung anmelden.",
            "Too many failed attempts without a connection. Please try again in {0} minute(s) or sign in with an internet connection."),
        ["Login_OfflineWrongCredentials"] = (
            "Der Server ist nicht erreichbar. Benutzername oder Passwort stimmen nicht mit der letzten Anmeldung auf diesem Gerät überein.",
            "The server cannot be reached. The user name or password does not match the last sign-in on this device."),

        ["Biometric_MethodFace"] = ("Face ID", "Face ID"),
        ["Biometric_MethodFingerprint"] = ("Fingerabdruck", "fingerprint"),
        ["Biometric_MethodGeneric"] = ("Biometrie", "biometrics"),
        ["Biometric_SignInFormat"] = ("Mit {0} anmelden", "Sign in with {0}"),
        ["Biometric_SignInHint"] = (
            "Meldet dich ohne Passwort an.",
            "Signs you in without a password."),
        ["Biometric_TitleFormat"] = ("Anmeldung mit {0}", "Sign in with {0}"),
        ["Biometric_SwitchHint"] = (
            "Schaltet die Anmeldung ohne Passwort für dieses Gerät ein oder aus.",
            "Turns password-free sign-in on or off for this device."),
        ["Biometric_PromptTitle"] = ("FoxyLeads", "FoxyLeads"),
        ["Biometric_Reason"] = (
            "Anmeldung bei FoxyLeads",
            "Sign in to FoxyLeads"),
        ["Biometric_EnableReason"] = (
            "Anmeldung ohne Passwort für dieses Gerät einrichten",
            "Set up password-free sign-in for this device"),
        ["Biometric_Hint"] = (
            "Einschalten, um sich auf diesem Gerät künftig ohne Passwort anzumelden.",
            "Turn on to sign in on this device without a password from now on."),
        ["Biometric_Enabled"] = (
            "Eingeschaltet für dieses Gerät.",
            "Turned on for this device."),
        ["Biometric_EnabledUntilFormat"] = (
            "Eingeschaltet für dieses Gerät, gültig bis {0}. Jede Anmeldung verlängert den Zeitraum.",
            "Turned on for this device, valid until {0}. Every sign-in extends that period."),
        ["Biometric_Disabled"] = (
            "Ausgeschaltet. Die Anmeldung läuft wieder über das Passwort.",
            "Turned off. Sign-in goes through the password again."),
        ["Biometric_NotEnrolled"] = (
            "Auf diesem Gerät ist noch kein Fingerabdruck und kein Gesicht hinterlegt. Das wird in den Geräteeinstellungen eingerichtet.",
            "No fingerprint or face is set up on this device yet. That is done in the device settings."),
        ["Biometric_Unavailable"] = (
            "Die biometrische Prüfung steht gerade nicht zur Verfügung.",
            "Biometric verification is not available right now."),
        ["Biometric_Invalidated"] = (
            "Face ID oder Touch ID wurde auf diesem Gerät geändert. Bitte melde dich mit deinem Passwort an und schalte die Anmeldung ohne Passwort in den Einstellungen wieder ein.",
            "Face ID or Touch ID has changed on this device. Please sign in with your password and turn passwordless sign-in back on in the settings."),
        ["Biometric_NotConfigured"] = (
            "Für dieses Gerät ist noch keine Anmeldung ohne Passwort eingerichtet. Das geht in den Einstellungen.",
            "Password-free sign-in is not set up on this device yet. You can do that in the settings."),
        ["Biometric_NeedsSession"] = (
            "Dafür ist eine gültige Anmeldung nötig. Bitte zuerst mit Passwort anmelden.",
            "That needs a valid sign-in. Please sign in with your password first."),
        ["Biometric_NeedsConnection"] = (
            "Zum Einrichten ist eine Internetverbindung nötig.",
            "Setting this up needs an internet connection."),
        ["Biometric_Revoked"] = (
            "Die Anmeldung ohne Passwort gilt für dieses Gerät nicht mehr. Bitte mit Passwort anmelden.",
            "Password-free sign-in is no longer valid for this device. Please sign in with your password."),
        ["Biometric_EnableFailed"] = (
            "Die Anmeldung ohne Passwort konnte nicht eingerichtet werden.",
            "Password-free sign-in could not be set up."),
        ["Biometric_EnableFailedFormat"] = (
            "Die Anmeldung ohne Passwort konnte nicht eingerichtet werden. HTTP {0}.",
            "Password-free sign-in could not be set up. HTTP {0}."),
        ["Biometric_ServerTooOld"] = (
            "Der Server kennt die Anmeldung ohne Passwort noch nicht. Dafür ist ein Update des Portals nötig.",
            "The server does not know password-free sign-in yet. That needs a portal update."),

        ["Password_Title"] = ("Passwort festlegen", "Set password"),
        ["Password_Heading"] = ("Eigenes Passwort festlegen", "Set your own password"),
        ["Password_Intro"] = (
            "Das vom Server gesetzte Passwort ist nur für die erste Anmeldung bestimmt. " +
            "Lege jetzt dein persönliches Passwort fest.",
            "The password set by the server is only meant for the first sign-in. " +
            "Please choose your own password now."),
        ["Password_New"] = ("Neues Passwort", "New password"),
        ["Password_NewPlaceholder"] = ("Mindestens 8 Zeichen", "At least 8 characters"),
        ["Password_Repeat"] = ("Passwort wiederholen", "Repeat password"),
        ["Password_RepeatPlaceholder"] = ("Passwort erneut eingeben", "Enter the password again"),
        ["Password_Save"] = ("Passwort speichern", "Save password"),
        ["Password_StoredSecurely"] = (
            "Das Passwort wird sicher auf dem Server gespeichert.",
            "The password is stored securely on the server."),
        ["Password_BothFieldsRequired"] = (
            "Bitte beide Passwortfelder ausfüllen.",
            "Please fill in both password fields."),
        ["Password_TooShort"] = (
            "Das Passwort muss mindestens 8 Zeichen lang sein.",
            "The password must be at least 8 characters long."),
        ["Password_Mismatch"] = (
            "Die eingegebenen Passwörter stimmen nicht überein.",
            "The passwords you entered do not match."),
        ["Password_EdgeWhitespace"] = (
            "Das Passwort darf nicht mit einem Leerzeichen beginnen oder enden.",
            "The password must not begin or end with a space."),
        ["Password_NeedsConnection"] = (
            "Zum Ändern des Passworts ist eine Internetverbindung nötig.",
            "Changing the password requires an internet connection."),
        ["Password_ChangeFailedHttpFormat"] = (
            "Das Passwort konnte nicht geändert werden. HTTP {0}.",
            "The password could not be changed. HTTP {0}."),
        ["Password_ChangeFailed"] = (
            "Das Passwort konnte nicht geändert werden.",
            "The password could not be changed."),
        ["Password_ChangeFailedFormat"] = (
            "Das Passwort konnte nicht geändert werden: {0}",
            "The password could not be changed: {0}"),
        ["Password_SavedTitle"] = ("Passwort gespeichert", "Password saved"),
        ["Password_SavedText"] = (
            "Dein persönliches Passwort wurde gespeichert. Melde dich damit erneut an.",
            "Your new password has been saved. Sign in again with it.")
    };
}
