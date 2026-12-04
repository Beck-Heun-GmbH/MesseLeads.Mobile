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
