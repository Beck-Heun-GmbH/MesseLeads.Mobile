namespace MesseLeads.Mobile.Services.DeviceAccess;

// Duenne Schicht vor den Geraetefunktionen.
//
// Die Dienste fuer Anmeldung und Synchronisation griffen direkt auf
// Schluesselbund, Einstellungen, Dateisystem und Netzstatus des Geraets zu.
// Ohne Geraet liessen sie sich deshalb nicht pruefen - ausgerechnet dort,
// wo Datenverlust und Abmeldefehler auftraten. Hinter diesen Schnittstellen
// stehen in der App die MAUI-Funktionen (MauiPlatform.cs), in den Tests
// einfache Attrappen.

/// <summary>Geschuetzter Speicher (iOS-Schluesselbund, Android Keystore).</summary>
public interface ISecureStore
{
    Task<string?> GetAsync(string key);

    Task SetAsync(string key, string value);

    bool Remove(string key);
}

/// <summary>Einfache Einstellungen, die keinen Schutz brauchen.</summary>
public interface IPreferenceStore
{
    string? GetString(string key);

    void SetString(string key, string? value);

    bool GetBool(string key, bool defaultValue);

    void SetBool(string key, bool value);
}

/// <summary>Verzeichnisse der App.</summary>
public interface IAppPaths
{
    /// <summary>Daten, die bleiben sollen: Datenbank, Kartenfotos.</summary>
    string DataDirectory { get; }
}

/// <summary>Netzstatus des Geraets.</summary>
public interface INetworkState
{
    /// <summary>
    /// Ob das Geraet gerade Internet hat. Im Zweifel <c>true</c>: Lieber einen
    /// Lauf starten als ihn grundlos verweigern.
    /// </summary>
    Task<bool> HasInternetAsync();
}

/// <summary>Angaben zum Geraet und zur App, die an den Server gehen.</summary>
public interface IAppEnvironment
{
    string DeviceName { get; }

    string AppVersion { get; }

    /// <summary>Buildnummer (CFBundleVersion bzw. versionCode), fuer die Updatepruefung.</summary>
    string AppBuild { get; }
}
