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
            "Your new password has been saved. Sign in again with it."),
        ["Shared_Title"] = (
            "Geteiltes Gerät",
            "Shared device"),
        ["Shared_Hint"] = (
            "Für Standgeräte, die mehrere Kollegen nutzen: Anmeldung mit Geräte-PIN, Abmeldung nach 15 Minuten ohne Bedienung, kein Face ID. Die Leads aller Benutzer werden im Hintergrund hochgeladen; jeder sieht nur seine eigenen.",
            "For booth devices shared by several colleagues: sign-in with a device PIN, sign-out after 15 minutes of inactivity, no Face ID. Leads of all users are uploaded in the background; everyone sees only their own."),
        ["Shared_SwitchHint"] = (
            "Schaltet den Modus für geteilte Geräte ein oder aus. Nur für Admins.",
            "Turns shared device mode on or off. Admins only."),
        ["Shared_AdminOnlyHint"] = (
            "Diese Einstellung kann nur ein Admin ändern.",
            "Only an admin can change this setting."),
        ["Shared_EnableQuestion"] = (
            "Dieses Gerät als geteiltes Gerät nutzen? Face ID wird dabei ausgeschaltet, und jeder Benutzer vergibt nach der Anmeldung eine PIN für dieses Gerät.",
            "Use this device as a shared device? Face ID will be turned off, and every user sets a PIN for this device after signing in."),
        ["Shared_DisableQuestion"] = (
            "Den Modus für geteilte Geräte ausschalten? Alle PINs auf diesem Gerät werden gelöscht. Noch nicht übertragene Leads der Kollegen werden weiter hochgeladen.",
            "Turn off shared device mode? All PINs on this device will be deleted. Colleagues' leads that have not been uploaded yet will still be uploaded."),
        ["Shared_Enable"] = (
            "Einschalten",
            "Turn on"),
        ["Shared_Disable"] = (
            "Ausschalten",
            "Turn off"),
        ["Shared_NeedsOnline"] = (
            "Den Modus kann nur ein Admin mit Verbindung zum Server umschalten. Bitte mit Passwort anmelden, während das Gerät online ist.",
            "Only an admin connected to the server can switch this mode. Please sign in with your password while the device is online."),
        ["Shared_AdminOnly"] = (
            "Nur Admins können den Modus für geteilte Geräte umschalten.",
            "Only admins can switch shared device mode."),
        ["Shared_BiometricOff"] = (
            "Auf einem geteilten Gerät ist die Anmeldung mit Face ID oder Fingerabdruck ausgeschaltet.",
            "On a shared device, sign-in with Face ID or fingerprint is turned off."),
        ["Shared_UsersTitle"] = (
            "Benutzer auf diesem Gerät",
            "Users on this device"),
        ["Shared_UsersEmpty"] = (
            "Noch hat sich niemand auf diesem Gerät angemeldet.",
            "Nobody has signed in on this device yet."),
        ["Shared_UserPinUntilFormat"] = (
            "PIN gültig bis {0}",
            "PIN valid until {0}"),
        ["Shared_UserPinExpired"] = (
            "PIN abgelaufen – Anmeldung mit Passwort nötig",
            "PIN expired – password sign-in required"),
        ["Shared_UserLocked"] = (
            "PIN gesperrt – Anmeldung mit Passwort nötig",
            "PIN locked – password sign-in required"),
        ["Shared_UserNoPin"] = (
            "Ohne PIN – offene Leads werden noch hochgeladen",
            "No PIN – pending leads are still being uploaded"),
        ["Shared_Remove"] = (
            "Entfernen",
            "Remove"),
        ["Shared_RemoveA11yFormat"] = (
            "{0} von diesem Gerät entfernen",
            "Remove {0} from this device"),
        ["Shared_RemoveQuestionFormat"] = (
            "{0} von diesem Gerät entfernen? Die PIN wird gelöscht; zum Anmelden braucht {0} dann wieder das Passwort.",
            "Remove {0} from this device? The PIN will be deleted; {0} will need their password to sign in again."),
        ["Shared_RemovePendingFormat"] = (
            "{0} Leads sind noch nicht übertragen. Sie bleiben auf dem Gerät und werden weiter im Hintergrund hochgeladen.",
            "{0} leads have not been uploaded yet. They stay on the device and will still be uploaded in the background."),
        ["Shared_TradeFairAdminOnly"] = (
            "Auf einem geteilten Gerät gilt die Messe für alle Benutzer. Ändern kann sie nur ein Admin.",
            "On a shared device the trade fair applies to all users. Only an admin can change it."),
        ["Shared_ColleaguesPendingFormat"] = (
            "{0} Leads von Kollegen warten noch auf die Übertragung.",
            "{0} leads from colleagues are still waiting to be uploaded."),
        ["Pin_Title"] = (
            "PIN für dieses Gerät",
            "PIN for this device"),
        ["Pin_Intro"] = (
            "Mit dieser PIN meldest du dich in den nächsten 7 Tagen an diesem Gerät an, ohne Passwort. Danach brauchst du einmal wieder dein Passwort.",
            "Use this PIN to sign in on this device for the next 7 days without your password. After that you will need your password once again."),
        ["Pin_Rules"] = (
            "4 bis 8 Ziffern. Einfache Folgen wie 1234, 0000 oder 1212 sind nicht erlaubt.",
            "4 to 8 digits. Simple sequences like 1234, 0000 or 1212 are not allowed."),
        ["Pin_New"] = (
            "PIN",
            "PIN"),
        ["Pin_Repeat"] = (
            "PIN wiederholen",
            "Repeat PIN"),
        ["Pin_Save"] = (
            "PIN speichern",
            "Save PIN"),
        ["Pin_Mismatch"] = (
            "Die beiden PINs stimmen nicht überein.",
            "The two PINs do not match."),
        ["Pin_ProblemLength"] = (
            "Die PIN muss 4 bis 8 Ziffern haben.",
            "The PIN must have 4 to 8 digits."),
        ["Pin_ProblemDigits"] = (
            "Die PIN darf nur Ziffern enthalten.",
            "The PIN may only contain digits."),
        ["Pin_ProblemSimple"] = (
            "Diese PIN ist zu leicht zu erraten. Bitte keine Folgen wie 1234, 0000 oder 1212.",
            "This PIN is too easy to guess. Please avoid sequences like 1234, 0000 or 1212."),
        ["Pin_SignOut"] = (
            "Abmelden",
            "Sign out"),
        ["Pin_WrongFormat"] = (
            "PIN falsch. Noch {0} Versuche, danach ist die PIN gesperrt.",
            "Wrong PIN. {0} attempts left before the PIN is locked."),
        ["Pin_Locked"] = (
            "Zu viele Fehlversuche – die PIN ist gesperrt. Bitte melde dich mit deinem Passwort an und vergib eine neue PIN.",
            "Too many failed attempts – the PIN is locked. Please sign in with your password and set a new PIN."),
        ["Pin_Expired"] = (
            "Deine letzte Anmeldung mit Passwort ist länger als 7 Tage her. Bitte melde dich mit deinem Passwort an.",
            "Your last sign-in with password was more than 7 days ago. Please sign in with your password."),
        ["Pin_NotSet"] = (
            "Für diesen Benutzer ist auf diesem Gerät keine PIN vergeben. Bitte mit Passwort anmelden.",
            "No PIN has been set for this user on this device. Please sign in with your password."),
        ["Pin_Revoked"] = (
            "Deine Anmeldung auf diesem Gerät wurde am Server aufgehoben. Bitte melde dich mit deinem Passwort an.",
            "Your sign-in on this device was revoked on the server. Please sign in with your password."),
        ["Login_PinUser"] = (
            "Benutzer",
            "User"),
        ["Login_PinUserPlaceholder"] = (
            "Benutzer wählen",
            "Choose user"),
        ["Login_Pin"] = (
            "PIN",
            "PIN"),
        ["Login_PinSubmit"] = (
            "Mit PIN anmelden",
            "Sign in with PIN"),
        ["Login_PinMissing"] = (
            "Bitte Benutzer wählen und PIN eingeben.",
            "Please choose a user and enter the PIN."),
        ["Login_UsePassword"] = (
            "Mit Benutzername und Passwort anmelden",
            "Sign in with user name and password"),
        ["Login_UsePin"] = (
            "Zurück zur Anmeldung mit PIN",
            "Back to PIN sign-in")
    };
}
