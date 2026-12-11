namespace MesseLeads.Mobile.Localization;

/// <summary>Sprachablage der Tests: immer Deutsch, nichts wird gespeichert.</summary>
public sealed partial class LocalizationService
{
    private static partial string? ReadStoredLanguage() => null;

    private static partial string? ReadDeviceLanguage() => null;

    private static partial void StoreLanguage(string code)
    {
    }
}
