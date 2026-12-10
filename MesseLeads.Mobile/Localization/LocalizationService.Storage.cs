namespace MesseLeads.Mobile.Localization;

/// <summary>
/// Wo die gewaehlte Sprache auf dem Geraet liegt. Eigene Datei, weil nur
/// dieser Teil MAUI braucht; die Tests setzen eine eigene Ablage ein.
/// </summary>
public sealed partial class LocalizationService
{
    private static partial string? ReadStoredLanguage() =>
        Preferences.Default.Get<string?>(PreferenceKey, null);

    private static partial void StoreLanguage(string code) =>
        Preferences.Default.Set(PreferenceKey, code);
}
