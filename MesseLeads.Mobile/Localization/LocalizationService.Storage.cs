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

    /// <remarks>
    /// Auf iOS die erste der bevorzugten Sprachen aus den Einstellungen. Die
    /// Kultur von .NET richtet sich dort nach den Sprachen, die das App-Paket
    /// ausweist, und taugt deshalb nicht als Auskunft ueber das Geraet.
    /// </remarks>
    private static partial string? ReadDeviceLanguage()
    {
        try
        {
#if IOS || MACCATALYST
            return Foundation.NSLocale.PreferredLanguages.FirstOrDefault();
#else
            return System.Globalization.CultureInfo.CurrentUICulture.Name;
#endif
        }
        catch (Exception)
        {
            return null;
        }
    }
}
